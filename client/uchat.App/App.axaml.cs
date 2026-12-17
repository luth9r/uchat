using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using uchat.App.DependencyInjection;
using uchat.App.Services;
using uchat.App.ViewModels;
using uchat.App.Views;

namespace uchat.App;

public sealed partial class App : Application
{
    public static string? InitialServerBaseUrl { get; set; }

    public ServiceProvider? Services { get; private set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Services = AppServiceCollectionExtensions.BuildUchatServiceProvider(
            new AppStartupOptions(InitialServerBaseUrl));

        var mainViewModel = Services.GetRequiredService<MainViewModel>();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new MainWindow { DataContext = mainViewModel };
            window.Closed += (_, _) =>
            {
                var provider = Services;
                Services = null;
                if (provider is not null)
                {
                    UiPlatformHelper.RunSafe(() => provider.DisposeAsync().AsTask());
                }
            };
            desktop.MainWindow = window;
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleViewPlatform)
        {
            singleViewPlatform.MainView = new MainView { DataContext = mainViewModel };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
