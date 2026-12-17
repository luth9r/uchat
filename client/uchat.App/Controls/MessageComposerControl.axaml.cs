using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class MessageComposerControl : UserControl
{
    private MainViewModel? _subscribedVm;

    public MessageComposerControl()
    {
        InitializeComponent();
        DraftTextBox.AddHandler(InputElement.KeyDownEvent, OnDraftKeyDown, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, OnComposerDragOver);
        AddHandler(DragDrop.DropEvent, OnComposerDrop);
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncViewModelSubscription(DataContext as MainViewModel);

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncViewModelSubscription(null);

    private void OnDataContextChanged(object? sender, EventArgs e) =>
        SyncViewModelSubscription(DataContext as MainViewModel);

    private void SyncViewModelSubscription(MainViewModel? nextVm)
    {
        if (ReferenceEquals(_subscribedVm, nextVm))
        {
            return;
        }

        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _subscribedVm = nextVm;
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.ReplyingToMessage) &&
            _subscribedVm?.ReplyingToMessage is not null)
        {
            Dispatcher.UIThread.Post(() =>
            {
                DraftTextBox.Focus();
                DraftTextBox.CaretIndex = DraftTextBox.Text?.Length ?? 0;
            }, DispatcherPriority.Background);
        }
    }

    private void OnDraftKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        if (e.Key == Key.V && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
        {
            UiPlatformHelper.RunSafe(() => TryAttachFromClipboardAsync(vm), vm.ReportAttachmentError);
            return;
        }

        if (e.Key != Key.Enter)
        {
            return;
        }

        var shouldSend = vm.SendWithEnter
            ? !e.KeyModifiers.HasFlag(KeyModifiers.Shift)
            : e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta);

        if (!shouldSend)
        {
            return;
        }

        e.Handled = true;
        if (vm.SendMessageCommand.CanExecute(null))
        {
            vm.SendMessageCommand.Execute(null);
        }
    }

    private async Task TryAttachFromClipboardAsync(MainViewModel vm)
    {
        var files = await UiPlatformHelper.TryGetClipboardFilesAsync(this);
        if (files.Count > 0)
        {
            await AttachStorageFilesAsync(vm, files);
            return;
        }

        var pngBytes = await UiPlatformHelper.TryGetClipboardPngBytesAsync(this);
        if (pngBytes is { Length: > 0 })
        {
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            vm.AttachFile($"clipboard-{stamp}.png", "image/png", pngBytes);
        }
    }

    private void OnRemovePendingAttachmentClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm &&
            sender is Control { DataContext: PendingAttachment attachment } &&
            vm.RemovePendingAttachmentCommand.CanExecute(attachment))
        {
            vm.RemovePendingAttachmentCommand.Execute(attachment);
        }
    }

    private void OnAttachFileClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        UiPlatformHelper.RunSafe(async () =>
        {
            var files = await UiPlatformHelper.PickFilesAsync(
                this,
                "Attach encrypted files",
                allowMultiple: true);
            await AttachStorageFilesAsync(vm, files);
        }, vm.ReportAttachmentError);
    }

    private void OnComposerDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = e.DataTransfer.Contains(DataFormat.File)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
    }

    private void OnComposerDrop(object? sender, DragEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        var files = e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>().ToList();
        if (files is null || files.Count == 0)
        {
            return;
        }

        e.Handled = true;
        UiPlatformHelper.RunSafe(() => AttachStorageFilesAsync(vm, files), vm.ReportAttachmentError);
    }

    private static async Task AttachStorageFilesAsync(MainViewModel vm, IEnumerable<IStorageFile> files)
    {
        foreach (var file in files)
        {
            var props = await file.GetBasicPropertiesAsync();
            if (props.Size > (ulong)AttachmentTransferService.MaxPlaintextAttachmentBytes)
            {
                vm.ReportAttachmentError($"'{file.Name}' exceeds the {AttachmentTransferService.MaxEncryptedAttachmentBytes / uchat.Contracts.ProtocolLimits.BytesPerMegabyte} MB limit.");
                continue;
            }

            await using var stream = await file.OpenReadAsync();
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            vm.AttachFile(file.Name, "application/octet-stream", ms.ToArray());
        }
    }

    private void OnEmojiClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && sender is Control { DataContext: string emoji })
        {
            vm.InsertEmoji(emoji);
            DraftTextBox.Focus();
        }
    }

    private void OnStickerClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm && sender is Control { DataContext: StickerItem sticker })
        {
            EmojiStickerButton.Flyout?.Hide();
            UiPlatformHelper.RunSafe(() => vm.SendStickerAsync(sticker), vm.ReportAttachmentError);
        }
    }
}
