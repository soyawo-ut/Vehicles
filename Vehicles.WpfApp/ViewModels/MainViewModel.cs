using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Vehicles.Core;
using Vehicles.Core.Storage;
using Vehicles.WpfApp.Services;

namespace Vehicles.WpfApp.ViewModels;

// Presentation only: commands, selection, busy state and messages. No SQL, no EF
// configuration, no "which storage mode?" checks and no copy of a domain rule:
// rules live in World, Vehicle and VehicleName, storage behind IWorldStorage.
public sealed class MainViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly IWorldStorage storage;
    private readonly StorageInfo info;
    private readonly IWorldFileExport exporter;
    private World world = new();
    private Vehicle? selected;
    private bool busy;
    private string status = "Ready. Add vehicles or load a saved world.";
    private string log = "";
    private string report = "";
    private string make = "", model = "", kind = "Car", distance = "10";
    private CancellationTokenSource? cts;
    private WorkResult[]? sequential, parallel;
    private long sequentialMs, parallelMs;
    public event PropertyChangedEventHandler? PropertyChanged;
    public MainViewModel(IWorldStorage storage, StorageInfo info, IWorldFileExport exporter)
    {
        this.exporter = exporter; this.storage = storage; this.info = info;
        world.Logged += Log;
        AddCommand = new(() => Edit(Add), () => !IsBusy);
        MoveCommand = new(() => Edit(Move), HasSelection);
        RemoveCommand = new(() => Edit(() => { world.Remove(Selected!); Selected = null; }), HasSelection);
        TransferCommand = new(() => Edit(() => { var v = Selected!; world.Transfer(v); Selected = v; Changed(nameof(SelectedGroup)); }), HasSelection);
        CrazyCommand = new(() => Edit(() => Selected!.CrazyAction()), HasSelection);
        ExportJsonCommand = new(() => Export("JSON"), () => !IsBusy);
        ExportXmlCommand = new(() => Export("XML"), () => !IsBusy);
        SaveCommand = new(Save, () => !IsBusy);
        LoadCommand = new(Load, () => !IsBusy);
        SequentialCommand = new(() => Calculate(false), () => !IsBusy);
        ParallelCommand = new(() => Calculate(true), () => !IsBusy);
        CancelCommand = new(() => cts?.Cancel(), () => IsBusy && cts is not null);
        ClearReportCommand = new(() => { Report = ""; InvalidateComparison(); }, () => !IsBusy);
    }
    public ReadOnlyObservableCollection<Vehicle> CarGarage => world.CarGarage.Items;
    public ReadOnlyObservableCollection<Vehicle> BoatGarage => world.BoatGarage.Items;
    public IReadOnlyList<string> Types => VehicleFactory.Kinds;
    public string Make { get => make; set { make = value; Changed(); } }
    public string Model { get => model; set { model = value; Changed(); } }
    public string Kind { get => kind; set { kind = value; Changed(); } }
    public string Distance { get => distance; set { distance = value; Changed(); } }
    public Vehicle? Selected { get => selected; set { selected = value; Changed(); Changed(nameof(SelectedCar)); Changed(nameof(SelectedBoat)); Changed(nameof(SelectedGroup)); Refresh(); } }
    public Vehicle? SelectedCar
    {
        get => Selected is not null && CarGarage.Contains(Selected) ? Selected : null;
        set { if (value is not null || SelectedCar is not null) Selected = value; }
    }
    public Vehicle? SelectedBoat
    {
        get => Selected is not null && BoatGarage.Contains(Selected) ? Selected : null;
        set { if (value is not null || SelectedBoat is not null) Selected = value; }
    }
    public string SelectedGroup => Selected is null ? "—" : world.GroupOf(Selected);
    public bool IsBusy { get => busy; private set { busy = value; Changed(); Changed(nameof(CanEdit)); Refresh(); } }
    public bool CanEdit => !IsBusy;
    public string Status { get => status; private set { status = value; Changed(); } }
    public string ActivityLog { get => log; private set { log = value; Changed(); } }
    public string Report { get => report; private set { report = value; Changed(); } }
    public string StorageDescription => $"DI: IWorldStorage → {info.Implementation} ({info.Mode})";
    public RelayCommand AddCommand { get; }
    public RelayCommand MoveCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand TransferCommand { get; }
    public RelayCommand CrazyCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ClearReportCommand { get; }
    public AsyncCommand ExportJsonCommand { get; }
    public AsyncCommand ExportXmlCommand { get; }
    public AsyncCommand SaveCommand { get; }
    public AsyncCommand LoadCommand { get; }
    public AsyncCommand SequentialCommand { get; }
    public AsyncCommand ParallelCommand { get; }
    private bool HasSelection() => !IsBusy && Selected is not null;
    private void Refresh()
    {
        AddCommand?.Refresh(); MoveCommand?.Refresh(); RemoveCommand?.Refresh(); TransferCommand?.Refresh();
        CrazyCommand?.Refresh(); CancelCommand?.Refresh(); ClearReportCommand?.Refresh();
        ExportJsonCommand?.Refresh(); ExportXmlCommand?.Refresh(); SaveCommand?.Refresh(); LoadCommand?.Refresh(); SequentialCommand?.Refresh(); ParallelCommand?.Refresh();
    }
    private void Edit(Action action)
    {
        try { action(); InvalidateComparison(); Status = "World updated. Save to keep this state."; }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // The domain refused the change (for example the garage rule); the world is unchanged.
            Status = ex.Message;
            Log("Refused: " + ex.Message);
        }
    }
    private void Add()
    {
        var vehicle = VehicleFactory.Create(Kind, Make, Model); // VehicleName checks make and model
        world.Add(vehicle);                                     // World picks the garage the rule allows
        Selected = vehicle; Make = ""; Model = "";
    }
    private void Move()
    {
        if (!double.TryParse(Distance, out var km)) throw new ArgumentException("Distance must be a number.");
        Log(Selected!.Move(km));
    }
    private async Task Export(string format)
    {
        try
        {
            IsBusy = true;
            if (await exporter.ExportAsync(world, format))
                Status = $"Exported current world ({format}).";
        }
        catch (Exception ex) { Error("Export failed", ex); }
        finally { IsBusy = false; }
    }
    private async Task Save()
    {
        try
        {
            IsBusy = true;
            // Where the world goes (file dialog, ADO.NET, EF Core) is the storage's business.
            await storage.SaveAsync(world);
            Status = $"Saved successfully ({info.Mode}).";
        }
        catch (OperationCanceledException) { Status = "Save cancelled. Nothing was written."; }
        catch (Exception ex) { Error("Save failed", ex); }
        finally { IsBusy = false; }
    }
    private async Task Load()
    {
        try
        {
            IsBusy = true;
            // The storage returns a complete, rule-checked world; only then the visible one is replaced.
            var replacement = await storage.LoadAsync();
            var old = world;
            world = replacement;
            world.Logged += Log;
            Selected = null;
            Changed(nameof(CarGarage)); Changed(nameof(BoatGarage));
            old.Dispose();
            InvalidateComparison();
            Status = $"Loaded {world.All.Count()} vehicles ({info.Mode}); IDs, types and garages restored.";
            Log(Status);
        }
        catch (OperationCanceledException) { Status = "Load cancelled. The current world was kept."; }
        catch (Exception ex) { Error("Load failed; current world was kept", ex); }
        finally { IsBusy = false; }
    }
    private async Task Calculate(bool inParallel)
    {
        if (!world.All.Any()) { Status = "Add vehicles first."; return; }
        cts = new(); IsBusy = true;
        var token = cts.Token;
        // Editing is disabled for the duration, preserving the comparison input.
        var input = world.All.ToArray();
        var timer = Stopwatch.StartNew();
        var results = new List<WorkResult>();
        Report += $"\n=== {(inParallel ? "Parallel" : "Sequential")} ===\n";
        try
        {
            if (inParallel)
            {
                Status = "Parallel calculations...";
                results.AddRange(await Task.WhenAll(input.Select(v => Task.Run(() => TripCalculator.Run(v, token)))));
                foreach (var r in results) AppendResult(r);
            }
            else
                foreach (var v in input)
                {
                    Status = $"Sequential: {v.Name}...";
                    var r = await Task.Run(() => TripCalculator.Run(v, token));
                    results.Add(r); AppendResult(r);
                }
            timer.Stop();
            if (inParallel) { parallel = results.ToArray(); parallelMs = timer.ElapsedMilliseconds; }
            else { sequential = results.ToArray(); sequentialMs = timer.ElapsedMilliseconds; }
            Report += $"Total: {timer.ElapsedMilliseconds} ms\n";
            if (parallel is not null && sequential is not null)
            {
                bool same = sequential.Select(r => (r.Name,r.State,r.Result)).SequenceEqual(parallel.Select(r => (r.Name,r.State,r.Result)));
                Report += $"Same results: {same}. Sequential: {sequentialMs} ms; parallel: {parallelMs} ms.\n";
                if (parallelMs > 0) Report += $"Sequential/parallel time ratio: {(double)sequentialMs / parallelMs:F2}\n";
            }
            Status = token.IsCancellationRequested ? "Calculations cancelled." : "Calculations finished.";
        }
        catch (Exception ex) { Error("Calculation failed", ex); }
        finally { cts.Dispose(); cts = null; IsBusy = false; }
    }
    private void AppendResult(WorkResult r) => Report += $"{r.Name}: {r.State}; {r.DurationMs} ms; {r.Result}\n";
    private void InvalidateComparison() { sequential = null; parallel = null; }
    private void Error(string title, Exception ex)
    {
        Trace.WriteLine(ex);
        var reason = ex.GetBaseException().Message;
        Status = $"{title}: {reason}";
        Log(Status);
    }
    private void Log(string text) => ActivityLog += text + Environment.NewLine;
    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
    public void Dispose() { cts?.Cancel(); world.Dispose(); }
}
