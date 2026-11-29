using Vehicles.Core.Storage;
namespace Vehicles.WpfApp.Services;
public sealed class WorldFileExport(JsonWorldStorage json, XmlWorldStorage xml, IFileDialogs dialogs) : IWorldFileExport
{
    public async Task<bool> ExportAsync(WorldDto world, string format)
    {
        var path = dialogs.ChooseSave(format);
        if (path is null) return false;
        IWorldStorage storage = format == "JSON" ? json : xml;
        await storage.SaveAsync(world, path);
        return true;
    }
}
