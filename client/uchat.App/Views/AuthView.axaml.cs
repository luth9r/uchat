using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using uchat.App.ViewModels;

namespace uchat.App.Views;

public sealed partial class AuthView : UserControl
{
    public AuthView()
    {
        InitializeComponent();
        AddHandler(InputElement.KeyDownEvent, OnAuthKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnAuthKeyDown(object? sender, KeyEventArgs e)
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
            !vm.IsAuthenticated &&
            !vm.IsBusy &&
            vm.SubmitAuthCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.SubmitAuthCommand.Execute(null);
        }
    }
}
