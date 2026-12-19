using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Input;
using Avalonia.Interactivity;
using uchat.App.ViewModels;

namespace uchat.App.Views;

public sealed partial class MainView : UserControl
{
    private TopLevel? _topLevel;
    private IInsetsManager? _insetsManager;
    private IInputPane? _inputPane;

    public MainView()
    {
        InitializeComponent();
        AttachedToVisualTree += OnAttachedToVisualTree;
        DetachedFromVisualTree += OnDetachedFromVisualTree;
    }

    private void OnAttachedToVisualTree(object? sender, VisualTreeAttachmentEventArgs e)
    {
        UnsubscribePlatformEvents();

        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is null)
        {
            return;
        }

        _topLevel.BackRequested += OnBackRequested;
        _topLevel.AddHandler(InputElement.KeyDownEvent, OnMainViewKeyDown, RoutingStrategies.Tunnel);

        _insetsManager = _topLevel.InsetsManager;
        if (_insetsManager is not null)
        {
            _insetsManager.SafeAreaChanged += OnSafeAreaChanged;
        }

        _inputPane = _topLevel.InputPane;
        if (_inputPane is not null)
        {
            _inputPane.StateChanged += OnInputPaneStateChanged;
        }

        UpdateSafeAreaPadding();
    }

    private void OnDetachedFromVisualTree(object? sender, VisualTreeAttachmentEventArgs e) =>
        UnsubscribePlatformEvents();

    private void UnsubscribePlatformEvents()
    {
        if (_topLevel is not null)
        {
            _topLevel.BackRequested -= OnBackRequested;
            _topLevel.RemoveHandler(InputElement.KeyDownEvent, OnMainViewKeyDown);
            _topLevel = null;
        }

        if (_insetsManager is not null)
        {
            _insetsManager.SafeAreaChanged -= OnSafeAreaChanged;
            _insetsManager = null;
        }

        if (_inputPane is not null)
        {
            _inputPane.StateChanged -= OnInputPaneStateChanged;
            _inputPane = null;
        }
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e) =>
        UpdateSafeAreaPadding();

    private void OnInputPaneStateChanged(object? sender, InputPaneStateEventArgs e) =>
        UpdateSafeAreaPadding();

    private void UpdateSafeAreaPadding()
    {
        var safe = _insetsManager?.SafeAreaPadding ?? default;
        var keyboardHeight = _inputPane?.State == InputPaneState.Open
            ? _inputPane.OccludedRect.Height
            : 0;

        SafeAreaHost.Padding = new Thickness(
            safe.Left,
            safe.Top,
            safe.Right,
            Math.Max(safe.Bottom, keyboardHeight));
    }

    private void OnBackRequested(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            var isCompact = Bounds.Width > 0 && Bounds.Width < UiBreakpoints.CompactThreshold;
            if (vm.TryHandleBackNavigation(isCompact))
            {
                e.Handled = true;
            }
        }
    }

    private void OnMainViewKeyDown(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            if (vm.TryHandleBackNavigation(isCompactViewport: false))
            {
                e.Handled = true;
            }

            return;
        }

        if (vm.HasFullscreenImage)
        {
            if (e.Key == Key.Left && vm.PreviousFullscreenImageCommand.CanExecute(null))
            {
                e.Handled = true;
                vm.PreviousFullscreenImageCommand.Execute(null);
            }
            else if (e.Key == Key.Right && vm.NextFullscreenImageCommand.CanExecute(null))
            {
                e.Handled = true;
                vm.NextFullscreenImageCommand.Execute(null);
            }

            return;
        }

        if (e.Key == Key.F &&
            (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)) &&
            vm.IsAuthenticated &&
            vm.SelectedChat is not null &&
            vm.ToggleChatSearchCommand.CanExecute(null))
        {
            e.Handled = true;
            vm.ToggleChatSearchCommand.Execute(null);
        }
    }
}
