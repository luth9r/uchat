using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class InviteOverlay : UserControl
{
    public InviteOverlay()
    {
        InitializeComponent();
        AcceptInviteBox.AddHandler(InputElement.KeyDownEvent, OnAcceptInviteKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnAcceptInviteKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter &&
            DataContext is MainViewModel vm &&
            vm.IsInvitePanelOpen &&
            vm.AcceptInviteCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.AcceptInviteCommand.Execute(null);
        }
    }
}
