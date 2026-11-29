namespace Vehicles.Core.Storage;

// Storage contract (salvestusleping): save the whole world as one snapshot, load it back.
// JSON/XML files, ADO.NET and EF Core implement the same meaning. The caller does not
// know where the data lives: there is no path parameter that a database would ignore.
// LoadAsync returns a complete, rule-checked World; the current world is not touched.
// OperationCanceledException means the user cancelled (for example a file dialog).
public interface IWorldStorage
{
    Task SaveAsync(World world, CancellationToken token = default);
    Task<World> LoadAsync(CancellationToken token = default);
}

// One file format. Files need a path, so the WPF FileWorldStorage asks the user for it
// and turns a format into IWorldStorage.
public interface IWorldFile
{
    string Format { get; }
    string Extension { get; }
    Task SaveAsync(WorldDto world, string path, CancellationToken token = default);
    Task<WorldDto> LoadAsync(string path, CancellationToken token = default);
}
