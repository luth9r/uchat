using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class EncryptionDemoOverlay : UserControl
{
    public EncryptionDemoOverlay()
    {
        InitializeComponent();
        DemoPlaintextBox.AddHandler(InputElement.KeyDownEvent, OnDemoInputKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnDemoInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter &&
            DataContext is MainViewModel vm &&
            vm.RunLiveEncryptionDemoCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.RunLiveEncryptionDemoCommand.Execute(null);
        }
    }
}
