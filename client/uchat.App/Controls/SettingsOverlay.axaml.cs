using Avalonia.Controls;
using Avalonia.Interactivity;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class SettingsOverlay : UserControl
{
    public SettingsOverlay()
    {
        InitializeComponent();
    }

    private void OnCopyAccountIdClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            UiPlatformHelper.RunSafe(() => UiPlatformHelper.CopyTextAsync(this, vm.CurrentUserIdText));
        }
    }
}
