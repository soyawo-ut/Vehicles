using Microsoft.Win32;
using System.Windows;

namespace Vehicles.WpfApp.Services;

public sealed class FileDialogs(string format) : IFileDialogs
{
    private string Filter => $"{format} world (*.{format.ToLowerInvariant()})|*.{format.ToLowerInvariant()}|All files (*.*)|*.*";
    public string? ChooseSave(string? exportFormat = null)
    {
        var selectedFormat = exportFormat ?? format;
        var dialog = new SaveFileDialog { Filter = $"{selectedFormat} world|*.{selectedFormat.ToLowerInvariant()}", DefaultExt = "." + selectedFormat.ToLowerInvariant(), AddExtension = true, OverwritePrompt = true, FileName = "world" };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }
    public string? ChooseLoad()
    {
        var dialog = new OpenFileDialog { Filter = Filter, CheckFileExists = true };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }
}

