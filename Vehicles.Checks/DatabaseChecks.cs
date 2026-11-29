using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Vehicles.Core;
using Vehicles.Core.Storage;
using Vehicles.Storage;
using Vehicles.Storage.Ef;
using Vehicles.WpfApp.Services;

namespace Vehicles.Checks;

// Checks that need the EF Core and SqlClient packages. Without arguments nothing connects
// to a database. With --localdb a temporary LocalDB database is created from the migrations,
// used by both storages and deleted again.
static class DatabaseChecks
{
    public static async Task RunAsync(Action<bool, string> check, string[] args)
    {
        // DI chooses the implementation of the same contract at startup.
        foreach (var (mode, type) in new[]
        {
            ("EF", typeof(EfWorldStorage)), ("ADO", typeof(SqlWorldStorage)),
            ("LocalDB", typeof(SqlWorldStorage)), ("JSON", typeof(FileWorldStorage))
        })
        {
            var services = new ServiceCollection();
            services.AddSingleton<IFileDialogs>(new FakeDialogs(null));
            services.AddWorldStorage(StorageSetup.ResolveMode("XML", new[] { "--storage=" + mode }),
                DesignTimeWorldContextFactory.LocalDbConnection);
            using var provider = services.BuildServiceProvider();
            check(provider.GetRequiredService<IWorldStorage>().GetType() == type, $"DI: --storage={mode} -> {type.Name}");
        }

        // The EF model: TPH, discriminator, shadow foreign key, migrations in sync with the model.
        await using (var db = new DesignTimeWorldContextFactory().CreateDbContext(Array.Empty<string>()))
        {
            var car = db.Model.FindEntityType(typeof(Car))!;
            var amphibian = db.Model.FindEntityType(typeof(AmphibiousCar))!;
            check(car.GetTableName() == "Vehicles" && amphibian.GetTableName() == "Vehicles" &&
                  amphibian.BaseType == car && (string?)amphibian.GetDiscriminatorValue() == "AmphibiousCar",
                  "EF: TPH maps the whole hierarchy to Vehicles with a Type discriminator");
            var vehicle = db.Model.FindEntityType(typeof(Vehicle))!;
            check(vehicle.FindProperty(WorldContext.GroupIdColumn)?.IsShadowProperty() == true &&
                  vehicle.GetForeignKeys().Single().PrincipalEntityType.ClrType == typeof(GroupRow),
                  "EF: garage membership is a shadow foreign key to Groups");
            var sql = db.Vehicles.OfType<Boat>().ToQueryString();
            check(sql.Contains("[Type] = N'Boat'"), "EF: OfType<Boat>() becomes a Type filter in SQL");
            check(db.Database.GetMigrations().SequenceEqual(new[] { "20261129153000_InitialCreate", "20261129154500_AddSnapshotSavedAt" }),
                  "EF: two migrations in order");
            check(!db.Database.HasPendingModelChanges(), "EF: the migrations snapshot matches the model");
        }

        if (!args.Contains("--localdb"))
        {
            Console.WriteLine("(LocalDB round trip skipped: run with --localdb on Windows.)");
            return;
        }
        await LocalDbRoundTripAsync(check);
    }

    private static async Task LocalDbRoundTripAsync(Action<bool, string> check)
    {
        string cs = DesignTimeWorldContextFactory.LocalDbConnection
            .Replace("Database=VehiclesUniverse;", $"Database=VehiclesChecks_{Guid.NewGuid():N};");
        var options = new DbContextOptionsBuilder<WorldContext>().UseSqlServer(cs).Options;
        await using var db = new WorldContext(options);
        try
        {
            await db.Database.MigrateAsync(); // the same migrations as dotnet ef database update
            var ef = new EfWorldStorage(new OptionsFactory(options));
            var ado = new SqlWorldStorage(cs);
            bool empty = false;
            try { (await ef.LoadAsync()).Dispose(); } catch (InvalidDataException) { empty = true; }
            check(empty, "LocalDB: load before the first save says nothing is saved");

            using var world = new World();
            var car = new Car("Honda", "CR-V"); car.Move(12.5);
            var boat = new Boat("Boat", "One"); boat.Move(3);
            var duck = new AmphibiousCar("Amphi", "One"); duck.Swim(7);
            world.Add(car); world.Add(boat); world.Add(duck); world.Transfer(duck);
            string expected = Json(world);

            await ef.SaveAsync(world);
            using (var viaAdo = await ado.LoadAsync())
                check(Json(viaAdo) == expected, "LocalDB: EF save -> ADO.NET load gives the same world");
            await ado.SaveAsync(world);
            using var viaEf = await ef.LoadAsync();
            check(Json(viaEf) == expected && viaEf.All.Single(v => v.Id == duck.Id) is AmphibiousCar,
                "LocalDB: ADO.NET save -> EF load keeps IDs, types and garages");
            var log = new List<string>();
            viaEf.Logged += log.Add;
            viaEf.All.Single(v => v.Id == duck.Id).CrazyAction();
            check(log.Count == 2 && log[1] == "Boat One signals.", "LocalDB: reactions work after an EF load");
            await ef.SaveAsync(viaEf);
            using var again = await ef.LoadAsync();
            check(again.All.Count() == 3 && again.All.Single(v => v.Id == duck.Id).Odometer == 8,
                "LocalDB: a second save replaces the snapshot");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static string Json(World world) => JsonSerializer.Serialize(WorldMapper.Capture(world));

    private sealed class OptionsFactory(DbContextOptions<WorldContext> options) : IDbContextFactory<WorldContext>
    {
        public WorldContext CreateDbContext() => new(options);
    }
}
