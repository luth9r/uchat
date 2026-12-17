using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Controls;

public sealed partial class MessageBubble : UserControl
{
    private MessageItemViewModel? _subscribedMessage;

    public MessageBubble()
    {
        InitializeComponent();
        EditTextBox.AddHandler(InputElement.KeyDownEvent, OnEditKeyDown, RoutingStrategies.Tunnel);
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncMessageSubscription(DataContext as MessageItemViewModel);

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncMessageSubscription(null);

    private void OnDataContextChanged(object? sender, EventArgs e) =>
        SyncMessageSubscription(DataContext as MessageItemViewModel);

    private void SyncMessageSubscription(MessageItemViewModel? nextMessage)
    {
        if (ReferenceEquals(_subscribedMessage, nextMessage))
        {
            return;
        }

        if (_subscribedMessage is not null)
        {
            _subscribedMessage.PropertyChanged -= OnMessagePropertyChanged;
        }

        _subscribedMessage = nextMessage;
        if (_subscribedMessage is not null)
        {
            _subscribedMessage.PropertyChanged += OnMessagePropertyChanged;
            if (_subscribedMessage.IsEditing)
            {
                FocusEditTextBox();
            }

            if (_subscribedMessage is { IsImageAttachment: true, HasAttachmentPreview: false })
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (FindMainViewModel() is { AutoLoadImagePreviews: true } vm && _subscribedMessage is { } msg)
                    {
                        _ = vm.LoadAttachmentPreviewAsync(msg);
                    }
                });
            }
        }
    }

    private void OnMessagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MessageItemViewModel.IsEditing) &&
            _subscribedMessage is { IsEditing: true })
        {
            FocusEditTextBox();
        }
    }

    private void FocusEditTextBox() =>
        Dispatcher.UIThread.Post(() =>
        {
            EditTextBox.Focus();
            EditTextBox.CaretIndex = EditTextBox.Text?.Length ?? 0;
        });

    private MainViewModel? FindMainViewModel() =>
        TopLevel.GetTopLevel(this)?.DataContext as MainViewModel
        ?? this.FindAncestorOfType<ItemsControl>()?.DataContext as MainViewModel;

    private void OnMoreMenuClick(object? sender, RoutedEventArgs e) =>
        BubbleBorder.ContextFlyout?.ShowAt(MoreButton);

    private void OnBubbleHolding(object? sender, HoldingRoutedEventArgs e)
    {
        if (e.HoldingState == HoldingState.Started &&
            DataContext is MessageItemViewModel { ShowMenuButton: true })
        {
            BubbleBorder.ContextFlyout?.ShowAt(BubbleBorder);
            e.Handled = true;
        }
    }

    private void OnBubbleDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (DataContext is not MessageItemViewModel { IsDeleted: false, IsEditing: false } msg ||
            FindMainViewModel() is not { } vm)
        {
            return;
        }

        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null ||
            (e.Source as Visual)?.FindAncestorOfType<TextBox>(includeSelf: true) is not null)
        {
            return;
        }

        switch (vm.DoubleClickActionIndex)
        {
            case 0 when vm.BeginReplyMessageCommand.CanExecute(msg):
                e.Handled = true;
                vm.BeginReplyMessageCommand.Execute(msg);
                break;
            case 1 when msg.CanReact:
                e.Handled = true;
                UiPlatformHelper.RunSafe(() => vm.ToggleReactionAsync(msg, vm.QuickReactionEmoji), vm.ReportAttachmentError);
                break;
        }
    }

    private void ExecuteMessageCommand(Func<MainViewModel, ICommand> commandSelector)
    {
        if (DataContext is MessageItemViewModel msg &&
            FindMainViewModel() is { } vm)
        {
            var command = commandSelector(vm);
            if (command.CanExecute(msg))
            {
                command.Execute(msg);
            }
        }
    }

    private void OnBubblePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            DataContext is not MessageItemViewModel { IsDeleted: false, IsEditing: false } msg ||
            FindMainViewModel() is not { IsSelectionMode: true } vm)
        {
            return;
        }

        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            return;
        }

        e.Handled = true;
        vm.ToggleMessageSelectionCommand.Execute(msg);
    }

    private void OnSelectMessageClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.ToggleMessageSelectionCommand);

    private void OnCopyMessageClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MessageItemViewModel msg)
        {
            UiPlatformHelper.RunSafe(() => UiPlatformHelper.CopyTextAsync(this, msg.Text));
        }
    }

    private void OnDownloadAttachmentClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MessageItemViewModel msg || FindMainViewModel() is not { } vm)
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
                    msg.AttachmentFileName ?? "attachment.bin",
                    bytes);
            }
        }, vm.ReportAttachmentError);
    }

    private void OnEditMessageClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.BeginEditMessageCommand);

    private void OnDeleteMessageClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.DeleteMessageCommand);

    private void OnSaveEditClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.SaveEditMessageCommand);

    private void OnCancelEditClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.CancelEditMessageCommand);

    private void OnReplyMessageClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.BeginReplyMessageCommand);

    private void OnReplyQuoteClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MessageItemViewModel msg &&
            FindMainViewModel() is { } vm)
        {
            vm.JumpToMessageById(msg.ReplyToMessageId);
        }
    }

    private void OnOpenImageClick(object? sender, RoutedEventArgs e) =>
        ExecuteMessageCommand(vm => vm.OpenFullscreenImageCommand);

    private void OnImagePreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            ExecuteMessageCommand(vm => vm.OpenFullscreenImageCommand);
        }
    }

    private void OnQuickReactionClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MessageItemViewModel msg &&
            sender is Control { Tag: string emoji } &&
            FindMainViewModel() is { } vm)
        {
            ReactButton.Flyout?.Hide();
            UiPlatformHelper.RunSafe(() => vm.ToggleReactionAsync(msg, emoji), vm.ReportAttachmentError);
        }
    }

    private void OnReactionBadgeClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MessageItemViewModel msg &&
            sender is Control { DataContext: ReactionBadgeViewModel badge } &&
            FindMainViewModel() is { } vm)
        {
            UiPlatformHelper.RunSafe(() => vm.ToggleReactionAsync(msg, badge.Emoji), vm.ReportAttachmentError);
        }
    }

    private void OnEditKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MessageItemViewModel msg || FindMainViewModel() is not { } vm)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (vm.CancelEditMessageCommand.CanExecute(msg))
            {
                vm.CancelEditMessageCommand.Execute(msg);
            }

            return;
        }

        if (e.Key == Key.Enter && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            e.Handled = true;
            if (vm.SaveEditMessageCommand.CanExecute(msg))
            {
                vm.SaveEditMessageCommand.Execute(msg);
            }
        }
    }
}
