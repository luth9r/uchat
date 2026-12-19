using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class SettingsOverlay : UserControl
{
    public SettingsOverlay()
    {
        InitializeComponent();
        ChangePasswordForm.AddHandler(InputElement.KeyDownEvent, OnChangePasswordKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnChangePasswordKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        if (DataContext is MainViewModel vm &&
            vm.IsChangingPassword &&
            !vm.IsBusy &&
            vm.SubmitChangePasswordCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.SubmitChangePasswordCommand.Execute(null);
        }
    }
}
