using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.WpfApp.Services;

// File dialogs are a UI service: only FileWorldStorage and the export ask for a path.
public interface IFileDialogs
{
    string? ChooseSave(IWorldFile file);
    string? ChooseLoad(IWorldFile file);
}

public sealed record StorageInfo(string Mode, string Implementation);

public interface IWorldFileExport
{
    Task<bool> ExportAsync(World world, string format);
}
