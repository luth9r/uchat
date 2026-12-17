using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace uchat.App.Controls;

public sealed partial class AvatarControl : UserControl
{
    public static readonly StyledProperty<double> AvatarSizeProperty =
        AvaloniaProperty.Register<AvatarControl, double>(nameof(AvatarSize), 42);

    public static readonly StyledProperty<string> InitialsProperty =
        AvaloniaProperty.Register<AvatarControl, string>(nameof(Initials), "?");

    public static readonly StyledProperty<IBrush?> AvatarBackgroundProperty =
        AvaloniaProperty.Register<AvatarControl, IBrush?>(nameof(AvatarBackground));

    public static readonly StyledProperty<Bitmap?> AvatarBitmapProperty =
        AvaloniaProperty.Register<AvatarControl, Bitmap?>(nameof(AvatarBitmap));

    public static readonly DirectProperty<AvatarControl, bool> HasImageProperty =
        AvaloniaProperty.RegisterDirect<AvatarControl, bool>(
            nameof(HasImage),
            o => o.HasImage);

    public static readonly DirectProperty<AvatarControl, double> InitialsFontSizeProperty =
        AvaloniaProperty.RegisterDirect<AvatarControl, double>(
            nameof(InitialsFontSize),
            o => o.InitialsFontSize);

    public AvatarControl()
    {
        InitializeComponent();
    }

    public double AvatarSize
    {
        get => GetValue(AvatarSizeProperty);
        set => SetValue(AvatarSizeProperty, value);
    }

    public string Initials
    {
        get => GetValue(InitialsProperty);
        set => SetValue(InitialsProperty, value);
    }

    public IBrush? AvatarBackground
    {
        get => GetValue(AvatarBackgroundProperty);
        set => SetValue(AvatarBackgroundProperty, value);
    }

    public Bitmap? AvatarBitmap
    {
        get => GetValue(AvatarBitmapProperty);
        set => SetValue(AvatarBitmapProperty, value);
    }

    public bool HasImage => AvatarBitmap is not null;
    public double InitialsFontSize => Math.Max(12, AvatarSize * 0.4);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AvatarBitmapProperty)
        {
            RaisePropertyChanged(HasImageProperty, default, HasImage);
        }
        else if (change.Property == AvatarSizeProperty)
        {
            RaisePropertyChanged(InitialsFontSizeProperty, default, InitialsFontSize);
        }
    }
}
