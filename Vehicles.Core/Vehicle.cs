using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Vehicles.Core;

public abstract class Vehicle : INotifyPropertyChanged
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Make { get; }
    public string Model { get; }
    public string Name => $"{Make} {Model}";
    public string Kind => GetType().Name;
    public double Odometer { get; private set; }
    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler? CrazyActionPerformed;

    protected Vehicle(string make, string model)
    {
        if (string.IsNullOrWhiteSpace(make)) throw new ArgumentException("Make is required.");
        if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("Model is required.");
        Make = make.Trim();
        Model = model.Trim();
    }

    internal void RestoreState(Guid id, double odometer)
    {
        if (id == Guid.Empty || !double.IsFinite(odometer) || odometer < 0)
            throw new InvalidDataException("Invalid ID or odometer.");
        Id = id;
        Odometer = odometer;
    }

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
