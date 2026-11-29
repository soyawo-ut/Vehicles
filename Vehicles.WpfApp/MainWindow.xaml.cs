using System.Windows;
using Vehicles.WpfApp.ViewModels;
namespace Vehicles.WpfApp;
public partial class MainWindow : Window
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        // Do not exit while a save/load is running; cancellation is available for calculations.
        Closing += (_, e) => { if (viewModel.IsBusy) e.Cancel = true; };
    }
}
