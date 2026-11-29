using System.Data;
using Microsoft.Data.SqlClient;
using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.Storage;

// ADO.NET implementation of IWorldStorage: hand-written parameterised SQL over the same tables
// that the EF Core migrations create (WorldInfo, Groups, Vehicles). One database = one snapshot.
public sealed class SqlWorldStorage(string connectionString) : IWorldStorage
{
    private const string MissingSchema =
        "WorldInfo row is missing. Create the schema first: dotnet ef database update (see README).";

    public async Task SaveAsync(World domainWorld, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(domainWorld);
        var world = WorldMapper.Capture(domainWorld); // plain values for the SQL parameters
        WorldMapper.Validate(world);
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        using var tx = connection.BeginTransaction(IsolationLevel.Serializable);
        try
        {
            // Serialize concurrent saves and loads through the singleton metadata row.
            using (var gate = new SqlCommand("SELECT Version FROM dbo.WorldInfo WITH (UPDLOCK,HOLDLOCK) WHERE Id=1", connection, tx))
            {
                if (await gate.ExecuteScalarAsync(token) is null) throw new InvalidDataException(MissingSchema);
            }
            using (var clear = new SqlCommand("DELETE FROM dbo.Vehicles; DELETE FROM dbo.Groups; UPDATE dbo.WorldInfo SET Version=@version, HasSnapshot=1, SavedAtUtc=SYSUTCDATETIME() WHERE Id=1;", connection, tx))
            {
                clear.Parameters.Add("@version", SqlDbType.Int).Value = world.Version;
                await clear.ExecuteNonQueryAsync(token);
            }
            foreach (var g in world.Groups)
            {
                using var cmd = new SqlCommand("INSERT INTO dbo.Groups(Id, Name) VALUES(@id,@name)", connection, tx);
                cmd.Parameters.Add("@id", SqlDbType.NVarChar, 20).Value = g.Id;
                cmd.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = g.Name;
                await cmd.ExecuteNonQueryAsync(token);
            }
            for (int i = 0; i < world.Vehicles.Count; i++)
            {
                var v = world.Vehicles[i];
                using var cmd = new SqlCommand("INSERT INTO dbo.Vehicles(Id,Type,Make,Model,Odometer,GroupId,SortOrder) VALUES(@id,@type,@make,@model,@km,@group,@order)", connection, tx);
                cmd.Parameters.Add("@id", SqlDbType.UniqueIdentifier).Value = v.Id;
                cmd.Parameters.Add("@type", SqlDbType.NVarChar, 30).Value = v.Type;
                cmd.Parameters.Add("@make", SqlDbType.NVarChar, 100).Value = v.Make;
                cmd.Parameters.Add("@model", SqlDbType.NVarChar, 100).Value = v.Model;
                cmd.Parameters.Add("@km", SqlDbType.Float).Value = v.Odometer;
                cmd.Parameters.Add("@group", SqlDbType.NVarChar, 20).Value = v.GroupId;
                cmd.Parameters.Add("@order", SqlDbType.Int).Value = i;
                await cmd.ExecuteNonQueryAsync(token);
            }
            tx.Commit();
        }
        catch { try { tx.Rollback(); } catch (SqlException) { } throw; }
    }
    public async Task<World> LoadAsync(CancellationToken token = default)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(token);
        using var tx = connection.BeginTransaction(IsolationLevel.Serializable);
        var dto = new WorldDto();
        using (var cmd = new SqlCommand("SELECT Version,HasSnapshot FROM dbo.WorldInfo WITH (HOLDLOCK) WHERE Id=1", connection, tx))
        using (var r = await cmd.ExecuteReaderAsync(token))
        {
            if (!await r.ReadAsync(token)) throw new InvalidDataException(MissingSchema);
            if (!r.GetBoolean(1)) throw new InvalidDataException("No saved world in the database yet.");
            dto.Version = r.GetInt32(0);
        }
        using (var cmd = new SqlCommand("SELECT Id,Name FROM dbo.Groups ORDER BY Id", connection, tx))
        using (var r = await cmd.ExecuteReaderAsync(token))
            while (await r.ReadAsync(token)) dto.Groups.Add(new() { Id = r.GetString(0), Name = r.GetString(1) });
        using (var cmd = new SqlCommand("SELECT Id,Type,Make,Model,Odometer,GroupId FROM dbo.Vehicles ORDER BY SortOrder", connection, tx))
        using (var r = await cmd.ExecuteReaderAsync(token))
            while (await r.ReadAsync(token)) dto.Vehicles.Add(new()
            {
                Id = r.GetGuid(0), Type = r.GetString(1), Make = r.GetString(2), Model = r.GetString(3),
                Odometer = r.GetDouble(4), GroupId = r.GetString(5)
            });
        WorldMapper.Validate(dto);
        tx.Commit();
        // The same domain path as files and EF: concrete types, rules, new reactions.
        return WorldMapper.Restore(dto);
    }
}
