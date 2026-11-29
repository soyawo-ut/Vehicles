using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vehicles.Core;

// Entity: a vehicle is identified by Id, not by its name or odometer.
// EF Core maps this hierarchy (TPH): it calls the public (make, model) constructors of
// Car, Boat and AmphibiousCar and fills Id and Odometer through their private setters.
public abstract class Vehicle : INotifyPropertyChanged
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Make { get; }
    public string Model { get; }
    public VehicleName Name => new(Make, Model);
    public string Kind => GetType().Name;
    public double Odometer { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CrazyActionPerformed;

    protected Vehicle(string make, string model)
    {
        var name = new VehicleName(make, model); // the value object checks the name
        Make = name.Make;
        Model = name.Model;
    }

    internal void RestoreState(Guid id, double odometer)
    {
        if (id == Guid.Empty || !double.IsFinite(odometer) || odometer < 0)
            throw new InvalidDataException("Invalid ID or odometer.");
        Id = id;
        Odometer = odometer;
    }

    // Domain rule of the entity: the odometer only grows, by a finite positive distance.
    protected void AddKm(double km)
    {
        if (!double.IsFinite(km) || km <= 0 || !double.IsFinite(Odometer + km))
            throw new ArgumentOutOfRangeException(nameof(km), "Distance must be finite and greater than zero.");
        Odometer += km;
        OnPropertyChanged(nameof(Odometer));
    }

    public abstract string Move(double km);
    public virtual string Signal() => $"{Name} signals.";
    public virtual string BlinkLights() => $"{Name} blinks lights.";
    public void CrazyAction()
    {
        Move(1);
        CrazyActionPerformed?.Invoke(this, EventArgs.Empty);
    }
    public override string ToString() => $"{Name} — {Odometer:0.##} km";
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
