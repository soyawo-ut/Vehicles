using System.Reflection;
using System.Text.Json;
using Vehicles.Checks;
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
void RejectNow(Action action, string name)
{
    bool rejected = false;
    try { action(); } catch { rejected = true; }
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
    // Files keep IDs, concrete types, odometer and garages (HW06 checks on the new IWorldFile).
    using var original = new World();
    var car = new Car("Honda", "CR-V"); car.Move(12.5);
    var boat = new Boat("Boat", "A & B <one>"); boat.Move(3);
    var amphibian = new AmphibiousCar("Amphi", "One"); amphibian.Swim(7);
    original.Add(car, "cars"); original.Add(boat, "boats"); original.Add(amphibian, "cars");
    original.Transfer(amphibian);
    var expected = WorldMapper.Capture(original);
    WorldDto Copy() => JsonSerializer.Deserialize<WorldDto>(JsonSerializer.Serialize(expected))!;
    foreach (IWorldFile file in new IWorldFile[] { new JsonWorldFile(), new XmlWorldFile() })
    {
        string name = file.GetType().Name;
        string path = Path.Combine(dir, name);
        await file.SaveAsync(expected, path);
        // A fresh instance simulates opening the file in another process.
        IWorldFile reader = file is JsonWorldFile ? new JsonWorldFile() : new XmlWorldFile();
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
        await Reject(() => file.SaveAsync(expected, path, cancelled.Token), name + ": cancelled save fails");
        Check(await File.ReadAllTextAsync(path) == oldBytes, name + ": cancelled save preserves file");
        await File.WriteAllTextAsync(path, "this is not a world");
        await Reject(() => file.LoadAsync(path), name + ": malformed file rejected");
        await Reject(() => file.LoadAsync(path + ".missing"), name + ": missing file rejected");
    }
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

    // HW07 domain: value object, entity identity, aggregate rule.
    var nameA = new VehicleName("Honda", "CR-V");
    var nameB = new VehicleName(" Honda ", "CR-V ");
    Check(nameA == nameB && !ReferenceEquals(nameA, nameB), "VehicleName: value object, equal by content");
    var twin1 = new Car("Honda", "CR-V");
    var twin2 = new Car("Honda", "CR-V");
    Check(twin1.Name == twin2.Name && twin1.Id != twin2.Id, "Vehicle: entity, same name but different Id");
    RejectNow(() => new VehicleName(" ", "X"), "VehicleName: empty make rejected");
    RejectNow(() => new VehicleName("A", new string('x', VehicleName.MaxLength + 1)), "VehicleName: 101 characters rejected");
    Check(new VehicleName("A", new string('x', VehicleName.MaxLength)).Model.Length == VehicleName.MaxLength,
        "VehicleName: 100 characters accepted");
    using (var rules = new World())
    {
        var sedan = new Car("Toyota", "Corolla");
        var yacht = new Boat("Yacht", "Blue");
        var duck = new AmphibiousCar("Duck", "Tour");
        rules.Add(sedan); rules.Add(yacht); rules.Add(duck);
        Check(rules.GroupOf(sedan) == World.CarGroup && rules.GroupOf(yacht) == World.BoatGroup &&
              rules.GroupOf(duck) == World.CarGroup, "World: a new vehicle goes to the garage the rule allows");
        RejectNow(() => rules.Transfer(sedan), "Rule: Car cannot move to the Boat garage");
        Check(rules.GroupOf(sedan) == World.CarGroup && rules.BoatGarage.Items.Count == 1,
            "Rule: a refused transfer changes nothing");
        RejectNow(() => rules.Transfer(yacht), "Rule: Boat cannot move to the Car garage");
        rules.Transfer(duck);
        Check(rules.GroupOf(duck) == World.BoatGroup, "Rule: AmphibiousCar can move to the Boat garage");
        RejectNow(() => rules.Add(new Boat("Sneaky", "Boat"), World.CarGroup), "Rule: Add cannot put a Boat in the Car garage");
        RejectNow(() => rules.Add(sedan), "World: the same vehicle cannot be added twice");
    }
    var badRule = Copy();
    badRule.Vehicles.First(v => v.Type == "Boat").GroupId = World.CarGroup;
    await Reject(() => Task.Run(() => WorldMapper.Restore(badRule)), "Rule: a saved file cannot put a Boat in the Car garage");
    Check(typeof(Repository<Vehicle>).GetMethod("Add", BindingFlags.Public | BindingFlags.Instance) is null &&
          typeof(Repository<Vehicle>).GetMethod("Remove", BindingFlags.Public | BindingFlags.Instance) is null,
          "Aggregate: garages change only through World");
    Check(VehicleFactory.Kinds.SequenceEqual(new[] { "Car", "Boat", "AmphibiousCar" }) &&
          VehicleFactory.Create("AmphibiousCar", "A", "B") is AmphibiousCar, "VehicleFactory: one place knows the types");

    // HW07 contract: the file adapter asks for the path, the contract has none.
    var dialogs = new FakeDialogs(Path.Combine(dir, "adapter.json"));
    IWorldStorage fileStorage = new FileWorldStorage(new JsonWorldFile(), dialogs);
    await fileStorage.SaveAsync(original);
    using (var again = await fileStorage.LoadAsync())
        Check(Canonical(WorldMapper.Capture(again)) == Canonical(expected), "FileWorldStorage: save and load through IWorldStorage");
    dialogs.NextPath = null;
    bool dialogCancelled = false;
    try { await fileStorage.SaveAsync(original); } catch (OperationCanceledException) { dialogCancelled = true; }
    Check(dialogCancelled, "FileWorldStorage: a closed dialog cancels the operation");

    var fake = new FakeStorage { Result = expected };
    using var vm = new MainViewModel(fake, new StorageInfo("JSON", "FakeStorage"), new FakeExporter());
    async Task Execute(AsyncCommand command)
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

    // HW07 ViewModel: rules come from the domain, storage details stay behind the contract.
    var carInView = vm.CarGarage.Single(v => v is not AmphibiousCar);
    vm.Selected = carInView; vm.TransferCommand.Execute(null);
    Check(vm.CarGarage.Contains(carInView) && vm.Status.Contains("cannot swim"), "ViewModel: shows the garage rule, nothing moves");
    vm.Kind = "Boat"; vm.Make = "Yacht"; vm.Model = "Blue"; vm.AddCommand.Execute(null);
    Check(vm.BoatGarage.Any(v => v.Name == new VehicleName("Yacht", "Blue")), "ViewModel: Add puts a Boat into the Boat garage");
    vm.Kind = "Car"; vm.Make = new string('x', VehicleName.MaxLength + 1); vm.Model = "Long"; vm.AddCommand.Execute(null);
    Check(vm.Status.Contains("maximum 100"), "ViewModel: the name rule comes from VehicleName");
    fake.Result = badRule;
    await Execute(vm.LoadCommand);
    Check(vm.Status.Contains("cannot drive") && vm.Status.Contains("current world was kept"), "ViewModel: load refused by the garage rule");
    fake.Cancel = true;
    await Execute(vm.SaveCommand);
    Check(vm.Status.StartsWith("Save cancelled"), "ViewModel: cancelled save is not an error");
    var dependencies = typeof(MainViewModel).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => f.FieldType);
    Check(!dependencies.Any(t => t == typeof(IFileDialogs) || t == typeof(WorldDto) ||
                               (t.Namespace ?? "").StartsWith("Microsoft.EntityFrameworkCore") ||
                               (t.Namespace ?? "").StartsWith("Microsoft.Data")),
        "ViewModel: no SQL, EF, DTO or file-dialog dependency");

    // DI choice of EF / ADO.NET, EF model and migrations (and LocalDB with --localdb).
    await DatabaseChecks.RunAsync(Check, args);
    Console.WriteLine($"\n{count} checks passed.");
}
finally { Directory.Delete(dir, recursive: true); }

sealed class FakeStorage : IWorldStorage
{
    public WorldDto Result { get; set; } = new();
    public Exception? Error { get; set; }
    public bool Cancel { get; set; }
    public Task SaveAsync(World world, CancellationToken token = default) =>
        Cancel ? Task.FromException(new OperationCanceledException("Save cancelled.")) : Task.CompletedTask;
    public Task<World> LoadAsync(CancellationToken token = default)
    {
        if (Error is not null) return Task.FromException<World>(Error);
        // Like a real storage: build and check the whole world before returning it.
        try { return Task.FromResult(WorldMapper.Restore(Result)); }
        catch (Exception ex) { return Task.FromException<World>(ex); }
    }
}
sealed class FakeDialogs(string? path) : IFileDialogs
{
    public string? NextPath { get; set; } = path;
    public string? ChooseSave(IWorldFile file) => NextPath;
    public string? ChooseLoad(IWorldFile file) => NextPath;
}
sealed class FakeExporter : IWorldFileExport
{
    public Task<bool> ExportAsync(World world, string format) => Task.FromResult(true);
}
