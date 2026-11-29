namespace Vehicles.Core;

// Subscriptions belong to the live world, never to its DTO.
public sealed class World : IDisposable
{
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
    private void Attach(Vehicle vehicle) => vehicle.CrazyActionPerformed += React;
    private void Detach(Vehicle vehicle) => vehicle.CrazyActionPerformed -= React;
    public string GroupOf(Vehicle vehicle) => CarGarage.Items.Contains(vehicle) ? "cars" : "boats";
    public Repository<Vehicle> Group(string id) => id switch
    {
        "cars" => CarGarage,
        "boats" => BoatGarage,
        _ => throw new InvalidDataException("Unknown group: " + id)
    };
    public void Add(Vehicle vehicle, string group, bool announce = true)
    {
        if (All.Any(x => x.Id == vehicle.Id)) throw new InvalidOperationException("Duplicate vehicle ID.");
        var target = Group(group);
        if (announce) foreach (var peer in target.Items) Logged?.Invoke(peer.Signal());
        target.Add(vehicle);
        if (announce) Logged?.Invoke($"Added {vehicle.Name} to {group}.");
    }
    public void Remove(Vehicle vehicle)
    {
        var group = Group(GroupOf(vehicle));
        if (!group.Remove(vehicle)) return;
        Logged?.Invoke($"Removed {vehicle.Name}.");
        foreach (var peer in group.Items) Logged?.Invoke(peer.BlinkLights());
    }
    public void Transfer(Vehicle vehicle)
    {
        var old = GroupOf(vehicle);
        if (!Group(old).Remove(vehicle)) throw new InvalidOperationException("Vehicle is not in this world.");
        Group(old == "cars" ? "boats" : "cars").Add(vehicle);
        Logged?.Invoke($"{vehicle.Name}: group {GroupOf(vehicle)}.");
    }
    private void React(object? sender, EventArgs e)
    {
        if (sender is not Vehicle actor) return;
        Logged?.Invoke($"CrazyAction: {actor.Name}, +1 km, group {GroupOf(actor)}.");
        foreach (var peer in Group(GroupOf(actor)).Items.Where(x => x != actor))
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
