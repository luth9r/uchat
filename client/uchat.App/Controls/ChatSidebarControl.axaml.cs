using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class ChatSidebarControl : UserControl
{
    public ChatSidebarControl()
    {
        InitializeComponent();
        ChatListBox.Tapped += OnChatListTapped;
    }

    private void OnChatListTapped(object? sender, TappedEventArgs e)
    {
        var item = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        if (item?.DataContext is ChatItemViewModel chat && DataContext is MainViewModel vm)
        {
            vm.OpenChat(chat);
        }
    }

    private void OnTogglePinChatClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: ChatItemViewModel chat } &&
            DataContext is MainViewModel vm &&
            vm.TogglePinChatCommand.CanExecute(chat))
        {
            vm.TogglePinChatCommand.Execute(chat);
        }
    }
}
