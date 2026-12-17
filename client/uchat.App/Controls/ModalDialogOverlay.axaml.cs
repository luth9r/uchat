using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace uchat.App.Controls;

public sealed partial class ModalDialogOverlay : UserControl
{
    public static readonly StyledProperty<bool> IsOpenProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, bool>(nameof(IsOpen));

    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, string>(nameof(Title), string.Empty);

    public static readonly StyledProperty<double> DialogMaxWidthProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, double>(nameof(DialogMaxWidth), 420);

    public static readonly StyledProperty<object?> HeaderActionProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, object?>(nameof(HeaderAction));

    public static readonly StyledProperty<object?> DialogContentProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, object?>(nameof(DialogContent));

    public static readonly StyledProperty<ICommand?> CloseCommandProperty =
        AvaloniaProperty.Register<ModalDialogOverlay, ICommand?>(nameof(CloseCommand));

    public ModalDialogOverlay()
    {
        InitializeComponent();
    }

    public bool IsOpen
    {
        get => GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public double DialogMaxWidth
    {
        get => GetValue(DialogMaxWidthProperty);
        set => SetValue(DialogMaxWidthProperty, value);
    }

    public object? HeaderAction
    {
        get => GetValue(HeaderActionProperty);
        set => SetValue(HeaderActionProperty, value);
    }

    public object? DialogContent
    {
        get => GetValue(DialogContentProperty);
        set => SetValue(DialogContentProperty, value);
    }

    public ICommand? CloseCommand
    {
        get => GetValue(CloseCommandProperty);
        set => SetValue(CloseCommandProperty, value);
    }

    private void OnBackdropPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Visual source &&
            source != ModalCard &&
            !ModalCard.IsVisualAncestorOf(source) &&
            CloseCommand is { } cmd &&
            cmd.CanExecute(null))
        {
            cmd.Execute(null);
        }
    }
}
