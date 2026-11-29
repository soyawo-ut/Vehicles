using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Vehicles.Core.Storage;
using Vehicles.Storage;
using Vehicles.WpfApp.Services;
using Vehicles.WpfApp.ViewModels;

namespace Vehicles.WpfApp;
public partial class App : Application
{
    private ServiceProvider? provider;
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(
                File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")))
                ?? throw new InvalidDataException("appsettings.json is empty.");
            string mode = settings.Storage;
            foreach (string arg in e.Args)
                if (arg.StartsWith("--storage=", StringComparison.OrdinalIgnoreCase)) mode = arg[10..];
            mode = mode.ToLowerInvariant() switch
            {
                "json" => "JSON", "xml" => "XML", "localdb" => "LocalDB",
                _ => throw new InvalidDataException("Storage must be JSON, XML or LocalDB.")
            };
            var services = new ServiceCollection();
            // Composition root: the ViewModel depends only on IWorldStorage.
            if (mode == "JSON") services.AddSingleton<IWorldStorage, JsonWorldStorage>();
            else if (mode == "XML") services.AddSingleton<IWorldStorage, XmlWorldStorage>();
            else services.AddSingleton<IWorldStorage>(_ => new SqlWorldStorage(settings.ConnectionString));
            string implementation = mode switch
            {
                "JSON" => nameof(JsonWorldStorage), "XML" => nameof(XmlWorldStorage), _ => nameof(SqlWorldStorage)
            };
            services.AddSingleton(new StorageInfo(mode, implementation));
            services.AddSingleton<IFileDialogs>(new FileDialogs(mode));
            services.AddSingleton<JsonWorldStorage>();
            services.AddSingleton<XmlWorldStorage>();
            services.AddSingleton<IWorldFileExport, WorldFileExport>();
            services.AddSingleton<MainViewModel>();
            services.AddSingleton<MainWindow>();
            provider = services.BuildServiceProvider();
            MainWindow = provider.GetRequiredService<MainWindow>();
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Startup failed", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }
    protected override void OnExit(ExitEventArgs e) { provider?.Dispose(); base.OnExit(e); }
}
public sealed class AppSettings
{
    public string Storage { get; set; } = "JSON";
    public string ConnectionString { get; set; } = "";
}
