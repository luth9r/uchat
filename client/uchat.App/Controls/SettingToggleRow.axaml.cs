using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;

namespace uchat.App.Controls;

public sealed partial class SettingToggleRow : UserControl
{
    public static readonly StyledProperty<string> LabelProperty =
        AvaloniaProperty.Register<SettingToggleRow, string>(nameof(Label), string.Empty);

    public static readonly StyledProperty<bool> IsCheckedProperty =
        AvaloniaProperty.Register<SettingToggleRow, bool>(
            nameof(IsChecked),
            defaultBindingMode: BindingMode.TwoWay);

    public SettingToggleRow()
    {
        InitializeComponent();
    }

    public string Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public bool IsChecked
    {
        get => GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }
}
