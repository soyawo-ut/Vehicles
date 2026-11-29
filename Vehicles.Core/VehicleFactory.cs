namespace Vehicles.Core;

// The only place that turns a type name into a concrete vehicle.
// Used by the UI "Add" button and by restoring a saved DTO, so both create the same types.
public static class VehicleFactory
{
    public static IReadOnlyList<string> Kinds { get; } = [nameof(Car), nameof(Boat), nameof(AmphibiousCar)];

    public static Vehicle Create(string kind, string make, string model) => kind switch
    {
        nameof(Car) => new Car(make, model),
        nameof(Boat) => new Boat(make, model),
        nameof(AmphibiousCar) => new AmphibiousCar(make, model),
        _ => throw new ArgumentException("Unknown vehicle type: " + kind)
    };
}
