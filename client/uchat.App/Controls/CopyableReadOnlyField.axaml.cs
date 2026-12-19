using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using uchat.App.Services;

namespace uchat.App.Controls;

public sealed partial class CopyableReadOnlyField : UserControl
{
    public static readonly StyledProperty<string?> DisplayTextProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, string?>(nameof(DisplayText));

    public static readonly StyledProperty<string?> CopyTextProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, string?>(nameof(CopyText));

    public static readonly StyledProperty<double> TextFontSizeProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, double>(nameof(TextFontSize), 12);

    public static readonly StyledProperty<bool> ShowVisibilityToggleProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, bool>(nameof(ShowVisibilityToggle));

    public static readonly StyledProperty<ICommand?> ToggleVisibilityCommandProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, ICommand?>(nameof(ToggleVisibilityCommand));

    public static readonly StyledProperty<string?> ToggleVisibilityToolTipProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, string?>(nameof(ToggleVisibilityToolTip));

    public CopyableReadOnlyField()
    {
        InitializeComponent();
    }

    public string? DisplayText
    {
        get => GetValue(DisplayTextProperty);
        set => SetValue(DisplayTextProperty, value);
    }

    public string? CopyText
    {
        get => GetValue(CopyTextProperty);
        set => SetValue(CopyTextProperty, value);
    }

    public double TextFontSize
    {
        get => GetValue(TextFontSizeProperty);
        set => SetValue(TextFontSizeProperty, value);
    }

    public bool ShowVisibilityToggle
    {
        get => GetValue(ShowVisibilityToggleProperty);
        set => SetValue(ShowVisibilityToggleProperty, value);
    }

    public ICommand? ToggleVisibilityCommand
    {
        get => GetValue(ToggleVisibilityCommandProperty);
        set => SetValue(ToggleVisibilityCommandProperty, value);
    }

    public string? ToggleVisibilityToolTip
    {
        get => GetValue(ToggleVisibilityToolTipProperty);
        set => SetValue(ToggleVisibilityToolTipProperty, value);
    }

    private void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        var value = CopyText ?? DisplayText;
        if (!string.IsNullOrEmpty(value))
        {
            UiPlatformHelper.RunSafe(() => UiPlatformHelper.CopyTextAsync(this, value));
        }
    }
}
