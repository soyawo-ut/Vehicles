using System.Data;
using Microsoft.EntityFrameworkCore;
using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.Storage.Ef;

// EF Core implementation of the same contract as SqlWorldStorage (ADO.NET).
// Every call is one unit of work with its own short-lived DbContext from the factory.
public sealed class EfWorldStorage(IDbContextFactory<WorldContext> factory) : IWorldStorage
{
    private const string MissingSchema =
        "WorldInfo row is missing. Create the schema first: dotnet ef database update (see README).";

    public async Task SaveAsync(World world, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        var members = world.Members(); // read the live world before the first await

        await using var db = await factory.CreateDbContextAsync(token);
        // Metadata, garages and membership are one operation: all of it or nothing.
        await using var tx = await db.Database.BeginTransactionAsync(token);

        // The first statement locks the metadata row, so two saves cannot mix their snapshots.
        int found = await db.WorldInfo
            .Where(x => x.Id == WorldInfoRow.SingletonId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Version, WorldMapper.FormatVersion)
                .SetProperty(x => x.HasSnapshot, true)
                .SetProperty(x => x.SavedAtUtc, (DateTime?)DateTime.UtcNow), token);
        if (found == 0) throw new InvalidDataException(MissingSchema);

        // A new snapshot replaces the old one completely (the same meaning as in ADO.NET).
        await db.Vehicles.ExecuteDeleteAsync(token);

        var groups = await db.Groups.ToDictionaryAsync(g => g.Id, token);
        foreach (var id in World.GroupIds)
        {
            if (groups.TryGetValue(id, out var row)) row.Name = World.GroupName(id);
            else db.Groups.Add(new GroupRow { Id = id, Name = World.GroupName(id) });
        }

        for (int i = 0; i < members.Count; i++)
        {
            // Add marks the vehicle Added. EF writes Type = Car / Boat / AmphibiousCar itself.
            var entry = db.Vehicles.Add(members[i].Vehicle);
            entry.Property(WorldContext.GroupIdColumn).CurrentValue = members[i].Group;
            entry.Property(WorldContext.SortOrderColumn).CurrentValue = i;
        }

        await db.SaveChangesAsync(token); // INSERT/UPDATE inside the same transaction
        await tx.CommitAsync(token);
    }

    public async Task<World> LoadAsync(CancellationToken token = default)
    {
        await using var db = await factory.CreateDbContextAsync(token);
        // Serializable and WorldInfo first: a save cannot change the snapshot while we read it.
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);

        var info = await db.WorldInfo.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == WorldInfoRow.SingletonId, token)
            ?? throw new InvalidDataException(MissingSchema);
        if (!info.HasSnapshot) throw new InvalidDataException("No saved world in the database yet.");
        if (info.Version != WorldMapper.FormatVersion)
            throw new InvalidDataException($"Unsupported world version (expected {WorldMapper.FormatVersion}).");

        var groups = await db.Groups.AsNoTracking().Select(g => g.Id).ToListAsync(token);
        if (!groups.ToHashSet().SetEquals(World.GroupIds))
            throw new InvalidDataException("Expected groups: cars and boats.");

        // TPH: EF reads the Type column and creates Car, Boat or AmphibiousCar objects.
        var rows = await db.Vehicles.AsNoTracking()
            .OrderBy(v => EF.Property<int>(v, WorldContext.SortOrderColumn))
            .Select(v => new { Vehicle = v, Group = EF.Property<string>(v, WorldContext.GroupIdColumn) })
            .ToListAsync(token);
        await tx.CommitAsync(token);

        // World.Restore puts every vehicle back through the domain rules and
        // reconnects the CrazyAction reactions inside the new garages.
        return World.Restore(rows.Select(r => new WorldMember(r.Vehicle, r.Group)));
    }
}
