using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.Views;

public sealed partial class ChatWorkspaceView : UserControl
{
    private double _savedLeftWidth = 280;
    private double _savedRightWidth = 280;
    private bool _isUpdatingLayout;
    private MainViewModel? _subscribedVm;
    private ObservableCollection<MessageItemViewModel>? _subscribedMessages;

    public ChatWorkspaceView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
        SizeChanged += OnWorkspaceSizeChanged;
        AddHandler(InputElement.KeyDownEvent, OnWorkspaceKeyDown, RoutingStrategies.Tunnel);
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncViewModelSubscription(DataContext as MainViewModel);

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        SyncViewModelSubscription(null);

    private void OnDataContextChanged(object? sender, EventArgs e) =>
        SyncViewModelSubscription(DataContext as MainViewModel);

    private void OnWorkspaceKeyDown(object? sender, KeyEventArgs e)
    {
        if (_subscribedVm is not { HasFullscreenImage: true })
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Left when _subscribedVm.PreviousFullscreenImageCommand.CanExecute(null):
                e.Handled = true;
                _subscribedVm.PreviousFullscreenImageCommand.Execute(null);
                break;
            case Key.Right when _subscribedVm.NextFullscreenImageCommand.CanExecute(null):
                e.Handled = true;
                _subscribedVm.NextFullscreenImageCommand.Execute(null);
                break;
        }
    }

    private void OnWorkspaceSizeChanged(object? sender, SizeChangedEventArgs e) =>
        ApplyResponsiveLayout();

    private void SyncViewModelSubscription(MainViewModel? nextVm)
    {
        if (ReferenceEquals(_subscribedVm, nextVm))
        {
            return;
        }

        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm.ChatActivated -= OnChatActivated;
            _subscribedVm.ScrollToMessageRequested -= OnScrollToMessageRequested;
        }

        UnsubscribeMessages();

        _subscribedVm = nextVm;
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged += OnViewModelPropertyChanged;
            _subscribedVm.ChatActivated += OnChatActivated;
            _subscribedVm.ScrollToMessageRequested += OnScrollToMessageRequested;
            SubscribeMessages(_subscribedVm.SelectedChat);
            ApplyResponsiveLayout();
        }
    }

    private void OnChatActivated()
    {
        if (_subscribedVm is not null && Bounds.Width > 0 && Bounds.Width < UiBreakpoints.CompactThreshold)
        {
            _subscribedVm.IsSidebarOpen = false;
            ApplyResponsiveLayout();
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_subscribedVm is null)
        {
            return;
        }

        if (e.PropertyName is nameof(MainViewModel.IsSidebarOpen) or nameof(MainViewModel.IsContactInfoOpen))
        {
            ApplyResponsiveLayout(e.PropertyName);
        }
        else if (e.PropertyName == nameof(MainViewModel.SelectedChat))
        {
            SubscribeMessages(_subscribedVm.SelectedChat);
            ApplyResponsiveLayout(e.PropertyName);
        }
    }

    private void SubscribeMessages(ChatItemViewModel? chat)
    {
        UnsubscribeMessages();
        if (chat is null)
        {
            return;
        }

        _subscribedMessages = chat.Messages;
        _subscribedMessages.CollectionChanged += OnMessagesCollectionChanged;

        var firstUnread = chat.Messages.FirstOrDefault(m => m.ShowUnreadSeparator);
        if (firstUnread is not null)
        {
            OnScrollToMessageRequested(firstUnread);
        }
        else
        {
            ScrollMessagesToEnd();
        }
    }

    private void UnsubscribeMessages()
    {
        if (_subscribedMessages is not null)
        {
            _subscribedMessages.CollectionChanged -= OnMessagesCollectionChanged;
            _subscribedMessages = null;
        }
    }

    private void OnMessagesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || _subscribedMessages is null)
        {
            return;
        }

        var addedEnd = e.NewStartingIndex + (e.NewItems?.Count ?? 0);
        if (addedEnd >= _subscribedMessages.Count)
        {
            ScrollMessagesToEnd();
        }
    }

    private void ScrollMessagesToEnd() =>
        Dispatcher.UIThread.Post(() => MessagesScrollViewer.ScrollToEnd(), DispatcherPriority.Background);

    private void OnScrollToBottomClick(object? sender, RoutedEventArgs e) =>
        MessagesScrollViewer.ScrollToEnd();

    private void OnCopySelectedMessagesClick(object? sender, RoutedEventArgs e)
    {
        if (_subscribedVm is not { IsSelectionMode: true } vm)
        {
            return;
        }

        var text = vm.BuildSelectedMessagesCopyText();
        UiPlatformHelper.RunSafe(async () =>
        {
            await UiPlatformHelper.CopyTextAsync(this, text);
            vm.ClearMessageSelectionCommand.Execute(null);
        });
    }

    private void OnMessagesScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var distanceFromBottom = MessagesScrollViewer.Extent.Height
            - MessagesScrollViewer.Viewport.Height
            - MessagesScrollViewer.Offset.Y;
        ScrollToBottomButton.IsVisible = MessagesScrollViewer.Viewport.Width > 0 && distanceFromBottom > 48;

        if (MessagesScrollViewer.Offset.Y <= 40 &&
            MessagesScrollViewer.Extent.Height > MessagesScrollViewer.Viewport.Height &&
            _subscribedVm is { SelectedChat.HasMore: true } vm &&
            vm.LoadOlderMessagesCommand.CanExecute(null))
        {
            vm.LoadOlderMessagesCommand.Execute(null);
        }
    }

    private void OnScrollToMessageRequested(MessageItemViewModel message)
    {
        if (_subscribedVm?.SelectedChat is null)
        {
            return;
        }

        var index = _subscribedVm.SelectedChat.Messages.IndexOf(message);
        if (index < 0)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            var container = MessagesItemsControl.ContainerFromIndex(index);
            container?.BringIntoView();
        }, DispatcherPriority.Background);
    }

    private void ApplyResponsiveLayout(string? changedProperty = null)
    {
        if (_isUpdatingLayout || _subscribedVm is null)
        {
            return;
        }

        _isUpdatingLayout = true;
        try
        {
            var width = Bounds.Width;
            var leftCol = WorkspaceGrid.ColumnDefinitions[0];
            var centerCol = WorkspaceGrid.ColumnDefinitions[2];
            var rightCol = WorkspaceGrid.ColumnDefinitions[4];

            CaptureSavedPanelWidths(width, leftCol, rightCol);

            var layout = WorkspaceLayoutCalculator.Calculate(new WorkspaceLayoutInput(
                Width: width,
                SavedLeftWidth: _savedLeftWidth,
                SavedRightWidth: _savedRightWidth,
                IsSidebarOpen: _subscribedVm.IsSidebarOpen,
                IsContactInfoOpen: _subscribedVm.IsContactInfoOpen,
                HasSelectedChat: _subscribedVm.SelectedChat is not null,
                ChangedProperty: changedProperty));

            if (layout.NextIsSidebarOpen.HasValue)
            {
                _subscribedVm.IsSidebarOpen = layout.NextIsSidebarOpen.Value;
            }

            if (layout.NextIsContactInfoOpen.HasValue)
            {
                _subscribedVm.IsContactInfoOpen = layout.NextIsContactInfoOpen.Value;
            }

            ApplyColumnSpec(leftCol, layout.Left);
            ApplyColumnSpec(centerCol, layout.Center);
            ApplyColumnSpec(rightCol, layout.Right);
            LeftSplitter.IsVisible = layout.LeftSplitterVisible;
            RightSplitter.IsVisible = layout.RightSplitterVisible;
        }
        finally
        {
            _isUpdatingLayout = false;
        }
    }

    private void CaptureSavedPanelWidths(double width, ColumnDefinition leftCol, ColumnDefinition rightCol)
    {
        if (width < UiBreakpoints.WideThreshold)
        {
            return;
        }

        if (leftCol.Width.IsAbsolute && leftCol.Width.Value > 0 && leftCol.ActualWidth >= WorkspaceLayoutCalculator.MinPanelWidth)
        {
            _savedLeftWidth = Math.Clamp(leftCol.ActualWidth, WorkspaceLayoutCalculator.MinPanelWidth, WorkspaceLayoutCalculator.MaxLeftPanelWidth);
        }

        if (rightCol.Width.IsAbsolute && rightCol.Width.Value > 0 && rightCol.ActualWidth >= WorkspaceLayoutCalculator.MinPanelWidth)
        {
            _savedRightWidth = Math.Clamp(rightCol.ActualWidth, WorkspaceLayoutCalculator.MinPanelWidth, WorkspaceLayoutCalculator.MaxRightPanelWidth);
        }
    }

    private static void ApplyColumnSpec(ColumnDefinition column, ColumnLayoutSpec spec)
    {
        column.MinWidth = spec.MinWidth;
        column.MaxWidth = spec.MaxWidth;
        column.Width = spec.Width;
    }
}
