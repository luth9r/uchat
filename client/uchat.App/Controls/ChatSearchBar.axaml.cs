using Avalonia.Controls;
using Avalonia.Interactivity;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class ChatSearchBar : UserControl
{
    public ChatSearchBar()
    {
        InitializeComponent();
    }

    private void OnSearchResultClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm &&
            sender is Control { DataContext: MessageItemViewModel msg } &&
            vm.JumpToMessageCommand.CanExecute(msg))
        {
            vm.JumpToMessageCommand.Execute(msg);
        }
    }
}
