namespace Vehicles.Core;

// Value object: make + model of a vehicle. It has no Id and is compared by content:
// new VehicleName("Honda", "CR-V") == new VehicleName("Honda", "CR-V") is true.
// Two vehicles can share a name and still be two entities, because their Ids differ.
// The name rule (required, trimmed, at most 100 characters) lives only here.
public sealed record VehicleName
{
    public const int MaxLength = 100;

    public VehicleName(string make, string model)
    {
        Make = Clean(make, nameof(Make));
        Model = Clean(model, nameof(Model));
    }

    public string Make { get; }
    public string Model { get; }

    public override string ToString() => $"{Make} {Model}";

    private static string Clean(string? value, string part)
    {
        var text = value?.Trim() ?? "";
        if (text.Length == 0) throw new ArgumentException($"{part} is required.");
        if (text.Length > MaxLength) throw new ArgumentException($"{part}: maximum {MaxLength} characters.");
        return text;
    }
}
