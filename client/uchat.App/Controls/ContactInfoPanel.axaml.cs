using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class ContactInfoPanel : UserControl
{
    public ContactInfoPanel()
    {
        InitializeComponent();
    }

    private void OnChooseAvatarClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        UiPlatformHelper.RunSafe(async () =>
        {
            var files = await UiPlatformHelper.PickFilesAsync(
                this,
                "Choose contact avatar",
                allowMultiple: false,
                [FilePickerFileTypes.ImageAll]);

            if (files.Count > 0)
            {
                await using var stream = await files[0].OpenReadAsync();
                await vm.SetContactAvatarAsync(stream, files[0].Name);
            }
        }, vm.ReportAttachmentError);
    }

    private void OnContactMessageClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm &&
            sender is Control { DataContext: MessageItemViewModel msg } &&
            vm.JumpToMessageCommand.CanExecute(msg))
        {
            vm.JumpToMessageCommand.Execute(msg);
        }
    }

    private void OnOpenMediaClick(object? sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (DataContext is MainViewModel vm &&
            sender is Control { DataContext: MessageItemViewModel msg } &&
            vm.OpenFullscreenImageCommand.CanExecute(msg))
        {
            vm.OpenFullscreenImageCommand.Execute(msg);
        }
    }
}
