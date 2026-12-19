using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Shouldly;

namespace uchat.App.Tests.TestSupport;

internal static class UiVisualInspector
{
    public const string CaptureEnvVar = "UCHAT_CAPTURE_SCREENSHOTS";
    public const string OutputDirEnvVar = "UCHAT_UI_SNAPSHOT_DIR";

    public static bool IsCaptureEnabled =>
        string.Equals(Environment.GetEnvironmentVariable(CaptureEnvVar), "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Environment.GetEnvironmentVariable(CaptureEnvVar), "true", StringComparison.OrdinalIgnoreCase);

    public static string ResolveOutputDirectory()
    {
        var configured = Environment.GetEnvironmentVariable(OutputDirEnvVar);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return Path.GetFullPath(configured);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "uchat.sln")))
        {
            dir = dir.Parent;
        }

        var repoRoot = dir?.FullName ?? Directory.GetCurrentDirectory();
        return Path.Combine(repoRoot, "artifacts", "ui-snapshots");
    }

    public static void VerifyAndOptionallyCapture(Window window, string snapshotName)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();

        using var frame = window.CaptureRenderedFrame();
        frame.ShouldNotBeNull($"Expected Skia headless renderer to produce a frame for '{snapshotName}'.");
        frame.PixelSize.Width.ShouldBeGreaterThan(0, $"Frame width for '{snapshotName}' must be positive.");
        frame.PixelSize.Height.ShouldBeGreaterThan(0, $"Frame height for '{snapshotName}' must be positive.");

        if (!IsCaptureEnabled)
        {
            return;
        }

        var outputDir = ResolveOutputDirectory();
        Directory.CreateDirectory(outputDir);

        var pngPath = Path.Combine(outputDir, $"{snapshotName}.png");
        frame.Save(pngPath);

        var treePath = Path.Combine(outputDir, $"{snapshotName}.tree.txt");
        File.WriteAllText(treePath, DumpVisualTree(window));
    }

    public static string DumpVisualTree(Window window)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Create(
            CultureInfo.InvariantCulture,
            $"Window {window.GetType().Name} Size={window.Bounds.Width:0.#}x{window.Bounds.Height:0.#} ClientSize={window.ClientSize.Width:0.#}x{window.ClientSize.Height:0.#}"));

        AppendVisualNode(sb, window, window, depth: 0);
        return sb.ToString();
    }

    private static void AppendVisualNode(StringBuilder sb, Visual node, Window root, int depth)
    {
        if (!node.IsVisible)
        {
            return;
        }

        var indent = new string(' ', depth * 2);
        var typeName = node.GetType().Name;
        var namePart = node is Control ctrl && !string.IsNullOrWhiteSpace(ctrl.Name)
            ? $" #{ctrl.Name}"
            : string.Empty;

        var topLeft = node.TranslatePoint(new Point(0, 0), root);
        var posPart = topLeft.HasValue
            ? string.Create(
                CultureInfo.InvariantCulture,
                $" @({topLeft.Value.X:0.#},{topLeft.Value.Y:0.#} {node.Bounds.Width:0.#}x{node.Bounds.Height:0.#})")
            : string.Create(
                CultureInfo.InvariantCulture,
                $" ({node.Bounds.Width:0.#}x{node.Bounds.Height:0.#})");

        var textPart = ExtractNodeSummary(node);
        sb.Append(indent).Append(typeName).Append(namePart).Append(posPart);
        if (!string.IsNullOrEmpty(textPart))
        {
            sb.Append(" — ").Append(textPart);
        }

        sb.AppendLine();

        foreach (var child in node.GetVisualChildren())
        {
            AppendVisualNode(sb, child, root, depth + 1);
        }
    }

    private static string ExtractNodeSummary(Visual node) => node switch
    {
        TextBlock tb when !string.IsNullOrWhiteSpace(tb.Text) => $"\"{Truncate(tb.Text)}\"",
        TextBox tb when !string.IsNullOrWhiteSpace(tb.Text) => $"text=\"{Truncate(tb.Text)}\"",
        TextBox tb when !string.IsNullOrWhiteSpace(tb.Watermark) => $"watermark=\"{Truncate(tb.Watermark)}\"",
        Button btn when btn.Content is string s && !string.IsNullOrWhiteSpace(s) => $"button=\"{Truncate(s)}\"",
        _ => string.Empty,
    };

    private static string Truncate(string value, int maxLength = 60)
    {
        var singleLine = value.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal);
        return singleLine.Length <= maxLength
            ? singleLine
            : string.Concat(singleLine.AsSpan(0, maxLength - 1), "…");
    }
}
