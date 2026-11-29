namespace Vehicles.Core.Storage;

// Plain data for JSON, XML and ADO.NET: no events, no UI, no rules.
public class WorldDto
{
    public int Version { get; set; }
    public List<GroupDto> Groups { get; set; } = new();
    public List<VehicleDto> Vehicles { get; set; } = new();
}
public class GroupDto
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}
public class VehicleDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public double Odometer { get; set; } = double.NaN;
    public string GroupId { get; set; } = "";
}
public static class WorldMapper
{
    public const int FormatVersion = 1;

    // Checks only the shape of saved data. Value rules (name, odometer, garage rule)
    // are not copied here: the domain checks them while Restore rebuilds the world.
    public static void Validate(WorldDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        if (dto.Version != FormatVersion)
            throw new InvalidDataException($"Unsupported world version (expected {FormatVersion}).");
        if (dto.Groups is null || dto.Vehicles is null)
            throw new InvalidDataException("Groups or vehicles are missing.");
        if (dto.Groups.Count != World.GroupIds.Count || dto.Groups.Any(g => g is null) ||
            !dto.Groups.Select(g => g.Id).ToHashSet().SetEquals(World.GroupIds) ||
            dto.Groups.Any(g => g.Name != World.GroupName(g.Id)))
            throw new InvalidDataException("Expected groups: cars / Car garage and boats / Boat garage.");
        var ids = new HashSet<Guid>();
        foreach (var v in dto.Vehicles)
        {
            if (v is null || v.Id == Guid.Empty || !ids.Add(v.Id))
                throw new InvalidDataException("A vehicle has a missing or duplicate ID.");
            if (!VehicleFactory.Kinds.Contains(v.Type))
                throw new InvalidDataException("Unknown vehicle type: " + v.Type);
            if (!World.GroupIds.Contains(v.GroupId))
                throw new InvalidDataException("Invalid group reference.");
        }
    }

    public static WorldDto Capture(World world) => new()
    {
        Version = FormatVersion,
        Groups = World.GroupIds.Select(id => new GroupDto { Id = id, Name = World.GroupName(id) }).ToList(),
        Vehicles = world.Members().Select(m => new VehicleDto
        {
            Id = m.Vehicle.Id, Type = m.Vehicle.Kind, Make = m.Vehicle.Make, Model = m.Vehicle.Model,
            Odometer = m.Vehicle.Odometer, GroupId = m.Group
        }).ToList()
    };

    // Creates the concrete types again; World.Restore applies the domain rules
    // and reconnects the reactions. A broken file never replaces the current world.
    public static World Restore(WorldDto dto)
    {
        Validate(dto);
        return World.Restore(dto.Vehicles.Select(v =>
        {
            var vehicle = VehicleFactory.Create(v.Type, v.Make, v.Model);
            vehicle.RestoreState(v.Id, v.Odometer);
            return new WorldMember(vehicle, v.GroupId);
        }));
    }
}
