using Avalonia.Controls;

namespace GPU_T.Views;

public partial class GeneralView : UserControl
{
    public GeneralView()
    {
        InitializeComponent();
    }

    private async void OnStressTestClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is not GPU_T.ViewModels.MainWindowViewModel vm) return;
        var win = new StressTestWindow(vm);
        if (Avalonia.Controls.TopLevel.GetTopLevel(this) is Avalonia.Controls.Window owner)
            await win.ShowDialog(owner);
        else
            win.Show();
    }
}
