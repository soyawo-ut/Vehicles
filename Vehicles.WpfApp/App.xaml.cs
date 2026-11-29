using System.IO;
using System.Text.Json;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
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
            string mode = StorageSetup.ResolveMode(settings.Storage, e.Args);
            var services = new ServiceCollection();
            // Composition root: the ViewModel depends only on IWorldStorage.
            // Here DI decides whether it is EF Core, ADO.NET, JSON or XML.
            services.AddSingleton<IFileDialogs, FileDialogs>();
            services.AddWorldStorage(mode, settings.ConnectionString);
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
    public string Storage { get; set; } = "EF";
    public string ConnectionString { get; set; } = "";
}
