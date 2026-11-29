using System.IO;
using Microsoft.Extensions.DependencyInjection;
using Vehicles.Core.Storage;
using Vehicles.Storage;
using Vehicles.Storage.Ef;

namespace Vehicles.WpfApp.Services;

// The only place that knows every storage implementation. A new mode changes this file
// and the DI registration, not the ViewModel.
public static class StorageSetup
{
    public const string Json = "JSON";
    public const string Xml = "XML";
    public const string Ado = "ADO.NET";
    public const string Ef = "EF Core";

    // --storage=... on the command line wins over appsettings.json.
    // "LocalDB" is the HW06 name of the ADO.NET mode and still works.
    public static string ResolveMode(string configured, IEnumerable<string> args)
    {
        string mode = configured;
        foreach (string arg in args)
            if (arg.StartsWith("--storage=", StringComparison.OrdinalIgnoreCase)) mode = arg["--storage=".Length..];
        return mode.Trim().ToLowerInvariant() switch
        {
            "json" => Json,
            "xml" => Xml,
            "ado" or "ado.net" or "adonet" or "localdb" => Ado,
            "ef" or "efcore" or "ef core" => Ef,
            _ => throw new InvalidDataException("Storage must be EF, ADO, JSON or XML.")
        };
    }

    // Registers file formats, the export and exactly one IWorldStorage for the chosen mode.
    // IFileDialogs is registered by the caller (WPF dialogs in the app, fakes in the checks).
    public static StorageInfo AddWorldStorage(this IServiceCollection services, string mode, string connectionString)
    {
        services.AddSingleton<JsonWorldFile>();
        services.AddSingleton<XmlWorldFile>();
        services.AddSingleton<IWorldFile>(sp => sp.GetRequiredService<JsonWorldFile>());
        services.AddSingleton<IWorldFile>(sp => sp.GetRequiredService<XmlWorldFile>());
        services.AddSingleton<IWorldFileExport, WorldFileExport>();

        StorageInfo info;
        switch (mode)
        {
            case Json:
                services.AddSingleton<IWorldStorage>(sp =>
                    new FileWorldStorage(sp.GetRequiredService<JsonWorldFile>(), sp.GetRequiredService<IFileDialogs>()));
                info = new(Json, $"{nameof(FileWorldStorage)} + {nameof(JsonWorldFile)}");
                break;
            case Xml:
                services.AddSingleton<IWorldStorage>(sp =>
                    new FileWorldStorage(sp.GetRequiredService<XmlWorldFile>(), sp.GetRequiredService<IFileDialogs>()));
                info = new(Xml, $"{nameof(FileWorldStorage)} + {nameof(XmlWorldFile)}");
                break;
            case Ado:
                services.AddSingleton<IWorldStorage>(_ => new SqlWorldStorage(connectionString));
                info = new(Ado, nameof(SqlWorldStorage));
                break;
            case Ef:
                services.AddEfWorldStorage(connectionString);
                info = new(Ef, nameof(EfWorldStorage));
                break;
            default:
                throw new InvalidDataException("Unknown storage mode: " + mode);
        }
        services.AddSingleton(info);
        return info;
    }
}
