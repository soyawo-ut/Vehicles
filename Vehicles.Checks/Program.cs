using System.Text.Json;
using Vehicles.Core;
using Vehicles.Core.Storage;
using Vehicles.WpfApp.Services;
using Vehicles.WpfApp.ViewModels;

int count = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception("FAIL: " + name);
    Console.WriteLine("PASS: " + name); count++;
}
async Task Reject(Func<Task> action, string name)
{
    bool rejected = false;
    try { await action(); } catch { rejected = true; }
    Check(rejected, name);
}
string Canonical(WorldDto dto) => JsonSerializer.Serialize(new
{
    dto.Version, Groups = dto.Groups.OrderBy(g => g.Id), Vehicles = dto.Vehicles.OrderBy(v => v.Id)
});
string dir = Path.Combine(Path.GetTempPath(), "VehiclesChecks-" + Guid.NewGuid());
Directory.CreateDirectory(dir);
try
{
    using var original = new World();
    var car = new Car("Honda", "CR-V"); car.Move(12.5);
    var boat = new Boat("Boat", "A & B <one>"); boat.Move(3);
    var amphibian = new AmphibiousCar("Amphi", "One"); amphibian.Swim(7);
    original.Add(car, "cars"); original.Add(boat, "boats"); original.Add(amphibian, "cars");
    original.Transfer(amphibian);
    var expected = WorldMapper.Capture(original);
    foreach (IWorldStorage store in new IWorldStorage[] { new JsonWorldStorage(), new XmlWorldStorage() })
    {
        string name = store.GetType().Name;
        string path = Path.Combine(dir, name);
        await store.SaveAsync(expected, path);
        // A fresh storage instance simulates opening the file in another process.
        IWorldStorage reader = store is JsonWorldStorage ? new JsonWorldStorage() : new XmlWorldStorage();
        using var restored = WorldMapper.Restore(await reader.LoadAsync(path));
        Check(Canonical(WorldMapper.Capture(restored)) == Canonical(expected), name + ": exact state round trip");
        Check(restored.All.Single(x => x.Id == amphibian.Id) is AmphibiousCar, name + ": runtime subtype");
        var log = new List<string>(); restored.Logged += log.Add;
        var actor = restored.All.Single(x => x.Id == amphibian.Id);
        actor.CrazyAction();
        Check(actor.Odometer == 8, name + ": CrazyAction changes restored state");
        Check(log.Count == 2 && log[1] == boat.Signal(), name + ": only same-group peer reacts once");
        restored.Transfer(actor); log.Clear(); actor.CrazyAction();
        Check(log.Count == 2 && log[1] == car.BlinkLights(), name + ": transfer reconnects subscriptions once");
        var oldBytes = await File.ReadAllTextAsync(path);
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Reject(() => store.SaveAsync(expected, path, cancelled.Token), name + ": cancelled save fails");
        Check(await File.ReadAllTextAsync(path) == oldBytes, name + ": cancelled save preserves file");
        await File.WriteAllTextAsync(path, "this is not a world");
        await Reject(() => store.LoadAsync(path), name + ": malformed file rejected");
        await Reject(() => store.LoadAsync(path + ".missing"), name + ": missing file rejected");
    }
    WorldDto Copy() => JsonSerializer.Deserialize<WorldDto>(JsonSerializer.Serialize(expected))!;
    foreach (var (name, mutate) in new (string, Action<WorldDto>)[] {
        ("version", d => d.Version = 42),
        ("duplicate ID", d => d.Vehicles[1].Id = d.Vehicles[0].Id),
        ("empty ID", d => d.Vehicles[0].Id = Guid.Empty),
        ("unknown type", d => d.Vehicles[0].Type = "Spaceship"),
        ("unknown group", d => d.Vehicles[0].GroupId = "missing"),
        ("negative state", d => d.Vehicles[0].Odometer = -1),
        ("nonfinite state", d => d.Vehicles[0].Odometer = double.NaN),
        ("empty name", d => d.Vehicles[0].Make = " "),
        ("null list", d => d.Vehicles = null!),
        ("null item", d => d.Vehicles[0] = null!) })
    {
        var bad = Copy(); mutate(bad);
        await Reject(() => Task.Run(() => WorldMapper.Restore(bad)), "validation: " + name);
    }
    var fake = new FakeStorage { Result = expected };
    using var vm = new MainViewModel(fake, new FakeDialogs(), new StorageInfo("JSON", "FakeStorage"), new FakeExporter());
    async Task Execute(Vehicles.WpfApp.ViewModels.AsyncCommand command)
    {
        command.Execute(null);
        for (int i = 0; i < 1000 && !command.CanExecute(null); i++) await Task.Delay(1);
        Check(!vm.IsBusy && command.CanExecute(null), "ViewModel command completes");
    }
    await Execute(vm.LoadCommand);
    var before = vm.CarGarage;
    var existing = vm.CarGarage[0];
    Check(existing.Id == car.Id, "ViewModel: load restores ID");
    vm.SelectedCar = existing;
    vm.SelectedBoat = vm.BoatGarage[0];
    vm.SelectedCar = null; // Clearing the other ListBox must not clear the new selection.
    Check(vm.Selected == vm.SelectedBoat && vm.Selected is not null, "ViewModel: independent garage selections");
    fake.Result = Copy(); fake.Result.Vehicles[0].Type = "Invalid";
    await Execute(vm.LoadCommand);
    Check(ReferenceEquals(before, vm.CarGarage) && ReferenceEquals(existing, vm.CarGarage[0]), "ViewModel: invalid DTO preserves exact live world");
    Check(vm.Status.Contains("current world was kept"), "ViewModel: understandable load failure");
    fake.Error = new IOException("Cannot read file");
    await Execute(vm.LoadCommand);
    Check(ReferenceEquals(before, vm.CarGarage), "ViewModel: I/O failure preserves world");
    vm.Selected = existing; vm.CrazyCommand.Execute(null);
    Check(existing.Odometer == 13.5, "ViewModel: world still usable after failed load");
    fake.Error = null; fake.Result = expected;
    await Execute(vm.LoadCommand);
    var detached = vm.ActivityLog;
    existing.CrazyAction();
    Check(vm.ActivityLog == detached, "ViewModel: old-world subscriptions disposed");
    Console.WriteLine($"\n{count} checks passed.");
}
finally { Directory.Delete(dir, recursive: true); }

sealed class FakeStorage : IWorldStorage
{
    public WorldDto Result { get; set; } = new();
    public Exception? Error { get; set; }
    public Task SaveAsync(WorldDto world, string path, CancellationToken token = default) => Task.CompletedTask;
    public Task<WorldDto> LoadAsync(string path, CancellationToken token = default) =>
        Error is null ? Task.FromResult(Result) : Task.FromException<WorldDto>(Error);
}
sealed class FakeDialogs : IFileDialogs
{
    public string? ChooseSave(string? format = null) => "test.json";
    public string? ChooseLoad() => "test.json";
}

sealed class FakeExporter : IWorldFileExport
{
    public Task<bool> ExportAsync(WorldDto world, string format) => Task.FromResult(true);
}
