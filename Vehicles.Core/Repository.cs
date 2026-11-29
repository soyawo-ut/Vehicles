using System.Collections.ObjectModel;

namespace Vehicles.Core;

public class Repository<T> where T : Vehicle
{
    private readonly ObservableCollection<T> items = new();
    public ReadOnlyObservableCollection<T> Items { get; }
    public event Action<T>? Added;
    public event Action<T>? Removed;
    public Repository() => Items = new(items);
    public void Add(T item)
    {
        if (items.Any(x => x.Id == item.Id)) throw new InvalidOperationException("Duplicate vehicle ID.");
        items.Add(item);
        Added?.Invoke(item);
    }
    public bool Remove(T item)
    {
        if (!items.Remove(item)) return false;
        Removed?.Invoke(item);
        return true;
    }
}
