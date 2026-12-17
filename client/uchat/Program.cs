using System.Globalization;
using Avalonia;

namespace uchat;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (args.Length != 2 || !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) || port is < 1 or > 65535)
        {
            Console.Error.WriteLine("Usage: uchat <ip> <port>");
            return 1;
        }

        uchat.App.App.InitialServerBaseUrl = $"http://{args[0]}:{port}";
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<uchat.App.App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
