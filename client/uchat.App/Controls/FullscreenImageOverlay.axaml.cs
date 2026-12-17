using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class FullscreenImageOverlay : UserControl
{
    public FullscreenImageOverlay()
    {
        InitializeComponent();
    }

    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!Equals(e.Source, FullscreenImage) &&
            !Equals(e.Source, FullscreenPrevButton) &&
            !Equals(e.Source, FullscreenNextButton) &&
            DataContext is MainViewModel vm)
        {
            vm.CloseFullscreenImageCommand.Execute(null);
        }
    }

    private void OnDownloadClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { FullscreenImageMessage: { } msg } vm)
        {
            return;
        }

        UiPlatformHelper.RunSafe(async () =>
        {
            var bytes = await vm.DownloadAttachmentAsync(msg);
            if (bytes is not null)
            {
                await UiPlatformHelper.SaveBytesAsync(
                    this,
                    "Save decrypted file",
                    msg.AttachmentFileName ?? "image.png",
                    bytes);
            }
        }, vm.ReportAttachmentError);
    }
}
