namespace Vehicles.Core;

// One vehicle and the garage it stands in. Storages save and restore the world as members.
public readonly record struct WorldMember(Vehicle Vehicle, string Group);

// Aggregate root: the world, its two garages (Repository<Vehicle>) and the vehicles in them.
// Garage membership changes only through Add, Remove and Transfer, so the UI, file and
// database loading and any other code pass the same rules (invariants):
//  - a vehicle ID is unique in the world and every vehicle stands in exactly one garage;
//  - the Car garage keeps vehicles that can drive, the Boat garage keeps vehicles that can swim.
// Reaction subscriptions belong to the live world, never to its DTO or database rows.
public sealed class World : IDisposable
{
    public const string CarGroup = "cars";
    public const string BoatGroup = "boats";
    public static IReadOnlyList<string> GroupIds { get; } = [CarGroup, BoatGroup];

    public Repository<Vehicle> CarGarage { get; } = new();
    public Repository<Vehicle> BoatGarage { get; } = new();
    public event Action<string>? Logged;
    public IEnumerable<Vehicle> All => CarGarage.Items.Concat(BoatGarage.Items);

    public World()
    {
        CarGarage.Added += Attach;
        BoatGarage.Added += Attach;
        CarGarage.Removed += Detach;
        BoatGarage.Removed += Detach;
    }

    public static string GroupName(string group) => group switch
    {
        CarGroup => "Car garage",
        BoatGroup => "Boat garage",
        _ => throw UnknownGroup(group)
    };

    // Garage rule: a vehicle may stand only where it can move by itself.
    public static bool Accepts(string group, Vehicle vehicle) => group switch
    {
        CarGroup => vehicle is IDriveable,
        BoatGroup => vehicle is ISwimmable,
        _ => throw UnknownGroup(group)
    };

    // A new vehicle goes to the garage the rule allows; AmphibiousCar starts in the Car garage.
    public static string DefaultGroupFor(Vehicle vehicle) => vehicle is IDriveable ? CarGroup : BoatGroup;

    // Builds a complete new world through Add, so a loaded world obeys the same rules
    // and gets new reaction subscriptions. On any error nothing half-built escapes.
    public static World Restore(IEnumerable<WorldMember> members)
    {
        var world = new World();
        try
        {
            foreach (var member in members) world.Add(member.Vehicle, member.Group, announce: false);
            return world;
        }
        catch { world.Dispose(); throw; }
    }

    public IReadOnlyList<WorldMember> Members() => All.Select(v => new WorldMember(v, GroupOf(v))).ToList();

    public string GroupOf(Vehicle vehicle) =>
        CarGarage.Items.Contains(vehicle) ? CarGroup
        : BoatGarage.Items.Contains(vehicle) ? BoatGroup
        : throw new InvalidOperationException("Vehicle is not in this world.");

    public Repository<Vehicle> Group(string id) => id switch
    {
        CarGroup => CarGarage,
        BoatGroup => BoatGarage,
        _ => throw UnknownGroup(id)
    };

    public void Add(Vehicle vehicle, bool announce = true) => Add(vehicle, DefaultGroupFor(vehicle), announce);

    public void Add(Vehicle vehicle, string group, bool announce = true)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        var target = Group(group);
        if (All.Any(x => x.Id == vehicle.Id)) throw new InvalidOperationException("Duplicate vehicle ID.");
        EnsureAccepts(group, vehicle);
        if (announce) foreach (var peer in target.Items) Logged?.Invoke(peer.Signal());
        target.Add(vehicle);
        if (announce) Logged?.Invoke($"Added {vehicle.Name} to {group}.");
    }

    public void Remove(Vehicle vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        var group = Group(GroupOf(vehicle));
        if (!group.Remove(vehicle)) return;
        Logged?.Invoke($"Removed {vehicle.Name}.");
        foreach (var peer in group.Items) Logged?.Invoke(peer.BlinkLights());
    }

    public void Transfer(Vehicle vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        var from = GroupOf(vehicle);
        var to = from == CarGroup ? BoatGroup : CarGroup;
        EnsureAccepts(to, vehicle); // checked before anything moves: a refused transfer changes nothing
        Group(from).Remove(vehicle);
        Group(to).Add(vehicle);
        Logged?.Invoke($"{vehicle.Name}: group {to}.");
    }

    private static void EnsureAccepts(string group, Vehicle vehicle)
    {
        if (Accepts(group, vehicle)) return;
        throw new InvalidOperationException(group == CarGroup
            ? $"{vehicle.Name} cannot drive, so the Car garage does not accept it."
            : $"{vehicle.Name} cannot swim, so the Boat garage does not accept it.");
    }

    private static InvalidDataException UnknownGroup(string group) => new("Unknown group: " + group);
    private void Attach(Vehicle vehicle) => vehicle.CrazyActionPerformed += React;
    private void Detach(Vehicle vehicle) => vehicle.CrazyActionPerformed -= React;

    private void React(object? sender, EventArgs e)
    {
        if (sender is not Vehicle actor) return;
        var group = GroupOf(actor);
        Logged?.Invoke($"CrazyAction: {actor.Name}, +1 km, group {group}.");
        foreach (var peer in Group(group).Items.Where(x => x != actor))
            Logged?.Invoke(peer is Boat ? peer.Signal() : peer.BlinkLights());
    }

    public void Dispose()
    {
        foreach (var vehicle in All) Detach(vehicle);
        CarGarage.Added -= Attach;
        BoatGarage.Added -= Attach;
        CarGarage.Removed -= Detach;
        BoatGarage.Removed -= Detach;
        Logged = null;
    }
}
