namespace Vehicles.WpfApp.Services;
public interface IFileDialogs
{
    string? ChooseSave(string? format = null);
    string? ChooseLoad();
}

public sealed record StorageInfo(string Mode, string Implementation);

public interface IWorldFileExport
{
    Task<bool> ExportAsync(Vehicles.Core.Storage.WorldDto world, string format);
}
