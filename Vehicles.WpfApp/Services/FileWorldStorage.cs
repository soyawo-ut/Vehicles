using Vehicles.Core;
using Vehicles.Core.Storage;

namespace Vehicles.WpfApp.Services;

// Adapter: a file format + a file dialog = IWorldStorage. Only file modes need a path,
// so the ViewModel no longer checks which storage mode is active before Save or Load.
public sealed class FileWorldStorage(IWorldFile file, IFileDialogs dialogs) : IWorldStorage
{
    public async Task SaveAsync(World world, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(world);
        var dto = WorldMapper.Capture(world);
        var path = dialogs.ChooseSave(file) ?? throw new OperationCanceledException("Save cancelled.");
        await file.SaveAsync(dto, path, token);
    }

    public async Task<World> LoadAsync(CancellationToken token = default)
    {
        var path = dialogs.ChooseLoad(file) ?? throw new OperationCanceledException("Load cancelled.");
        return WorldMapper.Restore(await file.LoadAsync(path, token));
    }
}
