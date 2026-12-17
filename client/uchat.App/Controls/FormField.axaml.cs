using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace uchat.App.Controls;

public sealed partial class FormField : UserControl
{
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<FormField, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<FormField, string>(
            nameof(Text),
            string.Empty,
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly StyledProperty<string> WatermarkProperty =
        AvaloniaProperty.Register<FormField, string>(nameof(Watermark), string.Empty);

    public static readonly StyledProperty<bool> IsPasswordProperty =
        AvaloniaProperty.Register<FormField, bool>(nameof(IsPassword));

    public static readonly StyledProperty<bool> IsPasswordRevealedProperty =
        AvaloniaProperty.Register<FormField, bool>(
            nameof(IsPasswordRevealed),
            defaultBindingMode: BindingMode.TwoWay);

    public static readonly DirectProperty<FormField, char> EffectivePasswordCharProperty =
        AvaloniaProperty.RegisterDirect<FormField, char>(
            nameof(EffectivePasswordChar),
            o => o.EffectivePasswordChar);

    public FormField()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string Watermark
    {
        get => GetValue(WatermarkProperty);
        set => SetValue(WatermarkProperty, value);
    }

    public bool IsPassword
    {
        get => GetValue(IsPasswordProperty);
        set => SetValue(IsPasswordProperty, value);
    }

    public bool IsPasswordRevealed
    {
        get => GetValue(IsPasswordRevealedProperty);
        set => SetValue(IsPasswordRevealedProperty, value);
    }

    public char EffectivePasswordChar => IsPassword && !IsPasswordRevealed ? '•' : '\0';

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsPasswordProperty || change.Property == IsPasswordRevealedProperty)
        {
            RaisePropertyChanged(EffectivePasswordCharProperty, default, EffectivePasswordChar);
        }
    }
}
