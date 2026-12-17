using Microsoft.Extensions.DependencyInjection;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.DependencyInjection;

public static class AppServiceCollectionExtensions
{
    public static ServiceProvider BuildUchatServiceProvider(AppStartupOptions? options = null)
    {
        var services = new ServiceCollection();
        services.AddUchatApp(options ?? new AppStartupOptions());
        return services.BuildServiceProvider();
    }

    public static IServiceCollection AddUchatApp(this IServiceCollection services, AppStartupOptions options)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(options);

        var config = ClientConfig.Load();
        if (!string.IsNullOrWhiteSpace(options.InitialServerBaseUrl))
        {
            config = config with { DefaultServerUrl = options.InitialServerBaseUrl.Trim() };
        }

        services.AddSingleton(options);
        services.AddSingleton(config);
        services.AddSingleton<MainViewModel>();

        return services;
    }
}
