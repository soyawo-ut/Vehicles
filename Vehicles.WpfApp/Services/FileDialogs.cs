using Microsoft.Win32;
using System.Windows;
using Vehicles.Core.Storage;

namespace Vehicles.WpfApp.Services;

public sealed class FileDialogs : IFileDialogs
{
    public string? ChooseSave(IWorldFile file)
    {
        var dialog = new SaveFileDialog
        {
            Filter = Filter(file), DefaultExt = "." + file.Extension, AddExtension = true,
            OverwritePrompt = true, FileName = "world"
        };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    public string? ChooseLoad(IWorldFile file)
    {
        var dialog = new OpenFileDialog { Filter = Filter(file) + "|All files (*.*)|*.*", CheckFileExists = true };
        return dialog.ShowDialog(Application.Current.MainWindow) == true ? dialog.FileName : null;
    }

    private static string Filter(IWorldFile file) => $"{file.Format} world (*.{file.Extension})|*.{file.Extension}";
}
