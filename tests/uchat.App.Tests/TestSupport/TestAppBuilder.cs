using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(uchat.App.Tests.TestAppBuilder))]

namespace uchat.App.Tests;

[CollectionDefinition("AvaloniaUi", DisableParallelization = true)]
public sealed class AvaloniaUiCollectionDefinition;

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<uchat.App.App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false,
            });
}
