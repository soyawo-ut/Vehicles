namespace Vehicles.Storage.Ef;

// Storage-only rows. The domain has no Group or WorldInfo classes: the garages live inside
// World, and the snapshot metadata is a database concern.
public sealed class GroupRow
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class WorldInfoRow
{
    public const int SingletonId = 1;
    public int Id { get; set; }
    public int Version { get; set; }
    public bool HasSnapshot { get; set; }
    public DateTime? SavedAtUtc { get; set; } // added by migration AddSnapshotSavedAt
}
