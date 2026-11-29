namespace Vehicles.Core.Storage;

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
    public static void Validate(WorldDto dto)
    {
        if (dto.Version != 1) throw new InvalidDataException("Unsupported world version (expected 1).");
        if (dto.Groups is null || dto.Vehicles is null)
            throw new InvalidDataException("Groups or vehicles are missing.");
        if (dto.Groups.Count != 2 || dto.Groups.Any(g => g is null) ||
            !dto.Groups.Select(g => g.Id).ToHashSet().SetEquals(new[] { "cars", "boats" }) ||
            dto.Groups.Any(g => g.Name != (g.Id == "cars" ? "Car garage" : "Boat garage")))
            throw new InvalidDataException("Expected groups: cars / Car garage and boats / Boat garage.");
        var ids = new HashSet<Guid>();
        foreach (var v in dto.Vehicles)
        {
            if (v is null || v.Id == Guid.Empty || !ids.Add(v.Id))
                throw new InvalidDataException("A vehicle has a missing or duplicate ID.");
            if (v.Type is not ("Car" or "Boat" or "AmphibiousCar"))
                throw new InvalidDataException("Unknown vehicle type: " + v.Type);
            if (string.IsNullOrWhiteSpace(v.Make) || string.IsNullOrWhiteSpace(v.Model) ||
                v.Make.Length > 100 || v.Model.Length > 100 || v.Make != v.Make.Trim() || v.Model != v.Model.Trim())
                throw new InvalidDataException("Make/model must be 1–100 characters without outer spaces.");
            if (!double.IsFinite(v.Odometer) || v.Odometer < 0)
                throw new InvalidDataException("Odometer must be finite and non-negative.");
            if (v.GroupId is not ("cars" or "boats")) throw new InvalidDataException("Invalid group reference.");
        }
    }
    public static WorldDto Capture(World world) => new()
    {
        Version = 1,
        Groups = new() { new() { Id = "cars", Name = "Car garage" }, new() { Id = "boats", Name = "Boat garage" } },
        Vehicles = world.All.Select(v => new VehicleDto
        {
            Id = v.Id, Type = v.Kind, Make = v.Make, Model = v.Model,
            Odometer = v.Odometer, GroupId = world.GroupOf(v)
        }).ToList()
    };
    public static World Restore(WorldDto dto)
    {
        Validate(dto);
        var world = new World();
        try
        {
            foreach (var v in dto.Vehicles)
            {
                Vehicle vehicle = v.Type switch
                {
                    "Car" => new Car(v.Make, v.Model),
                    "Boat" => new Boat(v.Make, v.Model),
                    "AmphibiousCar" => new AmphibiousCar(v.Make, v.Model),
                    _ => throw new InvalidDataException("Unknown type.")
                };
                vehicle.RestoreState(v.Id, v.Odometer);
                world.Add(vehicle, v.GroupId, announce: false);
            }
            return world;
        }
        catch { world.Dispose(); throw; }
    }
}
