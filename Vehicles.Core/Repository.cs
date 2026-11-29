using System.Collections.ObjectModel;

namespace Vehicles.Core;

// In-memory garage: an observable list of vehicles (the UI binds to Items).
// Add and Remove are internal: outside code reads the garage, but only World changes it,
// so nobody can skip the World rules with CarGarage.Add(...).
public class Repository<T> where T : Vehicle
{
    private readonly ObservableCollection<T> items = new();
    public ReadOnlyObservableCollection<T> Items { get; }
    public event Action<T>? Added;
    public event Action<T>? Removed;
    public Repository() => Items = new(items);
    internal void Add(T item)
    {
        if (items.Any(x => x.Id == item.Id)) throw new InvalidOperationException("Duplicate vehicle ID.");
        items.Add(item);
        Added?.Invoke(item);
    }
    internal bool Remove(T item)
    {
        if (!items.Remove(item)) return false;
        Removed?.Invoke(item);
        return true;
    }
}
