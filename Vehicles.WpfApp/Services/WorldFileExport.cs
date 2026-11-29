using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.WpfApp.Services;

// Export works in every mode: the current world is written to a JSON or XML file.
public sealed class WorldFileExport(IEnumerable<IWorldFile> files, IFileDialogs dialogs) : IWorldFileExport
{
    private readonly IReadOnlyList<IWorldFile> formats = files.ToList();

    public async Task<bool> ExportAsync(World world, string format)
    {
        var file = formats.FirstOrDefault(f => f.Format == format)
            ?? throw new ArgumentException("Unknown export format: " + format);
        var dto = WorldMapper.Capture(world);
        var path = dialogs.ChooseSave(file);
        if (path is null) return false;
        await file.SaveAsync(dto, path);
        return true;
    }
}
