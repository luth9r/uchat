using Avalonia.Threading;
using uchat.App.ViewModels;
using uchat.App.Views;

namespace uchat.App.Tests.TestSupport;

internal sealed class HeadlessWindowScope : IDisposable
{
    public const double DefaultDesktopWidth = 960;
    public const double DefaultDesktopHeight = 640;
    public const double WideDesktopWidth = 1200;
    public const double WideDesktopHeight = 760;
    public const double PhoneWidth = 360;
    public const double PhoneHeight = 800;
    public const double PhoneMinWidth = 320;

    private HeadlessWindowScope(MainWindow window)
    {
        Window = window;
    }

    public MainWindow Window { get; }

    public static HeadlessWindowScope OpenDesktop(
        MainViewModel viewModel,
        double width = DefaultDesktopWidth,
        double height = DefaultDesktopHeight) =>
        Open(viewModel, width, height, minWidth: null);

    public static HeadlessWindowScope OpenPhone(
        MainViewModel viewModel,
        double width = PhoneWidth,
        double height = PhoneHeight) =>
        Open(viewModel, width, height, minWidth: PhoneMinWidth);

    private static HeadlessWindowScope Open(
        MainViewModel viewModel,
        double width,
        double height,
        double? minWidth)
    {
        var window = new MainWindow
        {
            DataContext = viewModel,
            Width = width,
            Height = height,
        };

        if (minWidth.HasValue)
        {
            window.MinWidth = minWidth.Value;
        }

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return new HeadlessWindowScope(window);
    }

    public void Dispose() => Window.Close();
}
