using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Vehicles.Storage.Ef;

// Design-time factory: only the dotnet-ef tool uses it (migrations add, database update),
// without starting the WPF window. The running app gets IDbContextFactory<WorldContext> from DI.
// Another database: dotnet ef database update --connection "Server=...;Database=...;..."
public sealed class DesignTimeWorldContextFactory : IDesignTimeDbContextFactory<WorldContext>
{
    public const string LocalDbConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=VehiclesUniverse;Integrated Security=True;" +
        "Encrypt=True;TrustServerCertificate=True;Connect Timeout=15;";

    public WorldContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<WorldContext>()
            .UseSqlServer(LocalDbConnection)
            .Options;
        return new WorldContext(options);
    }
}
