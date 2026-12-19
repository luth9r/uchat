using System.Diagnostics;
using System.Globalization;

namespace uchat_server.Infrastructure.Daemon;

public static class DaemonLauncher
{
    private const string DaemonFlag = "--daemon";
    private const string DaemonizedChildFlag = "--daemonized";
    private const int MinPort = 1;
    private const int MaxPort = 65535;

    public static bool TryParsePort(string[] args, out int port)
    {
        port = 0;
        return args.Length > 0
            && int.TryParse(args[0], out port)
            && port is >= MinPort and <= MaxPort;
    }

    public static bool ShouldRunHost(string[] args, int port)
    {
        if (!args.Contains(DaemonFlag, StringComparer.Ordinal) ||
            args.Contains(DaemonizedChildFlag, StringComparer.Ordinal))
        {
            if (!args.Contains(DaemonizedChildFlag, StringComparer.Ordinal))
            {
                Console.WriteLine($"uchat_server PID: {Environment.ProcessId}");
                Console.WriteLine($"Scalar API Reference: http://localhost:{port}/scalar/v1");
            }

            return true;
        }

        var exePath = Environment.ProcessPath
            ?? throw new InvalidOperationException("Unable to resolve current executable path.");

        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false,
        };

        startInfo.ArgumentList.Add(port.ToString(CultureInfo.InvariantCulture));
        startInfo.ArgumentList.Add(DaemonizedChildFlag);
        startInfo.Environment.Remove("DOTNET_DiagnosticPorts");

        using var child = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start uchat_server daemon process.");

        Console.WriteLine($"uchat_server started as daemon. PID: {child.Id}");
        Console.WriteLine($"Scalar API Reference: http://localhost:{port}/scalar/v1");
        return false;
    }
}
