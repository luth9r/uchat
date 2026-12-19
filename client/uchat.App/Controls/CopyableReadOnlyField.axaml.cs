using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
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

    public static readonly StyledProperty<bool> IsSecretProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, bool>(nameof(IsSecret));

    public static readonly StyledProperty<bool> IsRevealedProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, bool>(
            nameof(IsRevealed),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string?> ToggleVisibilityToolTipProperty =
        AvaloniaProperty.Register<CopyableReadOnlyField, string?>(nameof(ToggleVisibilityToolTip));

    public static readonly DirectProperty<CopyableReadOnlyField, char> EffectivePasswordCharProperty =
        AvaloniaProperty.RegisterDirect<CopyableReadOnlyField, char>(
            nameof(EffectivePasswordChar),
            o => o.EffectivePasswordChar);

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

    public bool IsSecret
    {
        get => GetValue(IsSecretProperty);
        set => SetValue(IsSecretProperty, value);
    }

    public bool IsRevealed
    {
        get => GetValue(IsRevealedProperty);
        set => SetValue(IsRevealedProperty, value);
    }

    public string? ToggleVisibilityToolTip
    {
        get => GetValue(ToggleVisibilityToolTipProperty);
        set => SetValue(ToggleVisibilityToolTipProperty, value);
    }

    public char EffectivePasswordChar => IsSecret && !IsRevealed ? '•' : '\0';

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsSecretProperty || change.Property == IsRevealedProperty)
        {
            RaisePropertyChanged(EffectivePasswordCharProperty, default, EffectivePasswordChar);
        }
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
