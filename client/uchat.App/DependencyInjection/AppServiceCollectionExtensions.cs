using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using uchat.App.Services;
using uchat.App.ViewModels;

namespace uchat.App.DependencyInjection;

public static class AppServiceCollectionExtensions
{
    private static IServiceCollection AddUchatApp(
        this IServiceCollection services,
        AppStartupOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(options ?? new AppStartupOptions());
        services.TryAddSingleton(_ => ClientConfig.Load());
        services.TryAddSingleton<LocalAccountStore>();
        services.TryAddSingleton<IUchatApiClientFactory, DefaultUchatApiClientFactory>();
        services.TryAddSingleton<ISseEventClientFactory, DefaultSseEventClientFactory>();
        services.TryAddTransient<AttachmentPreviewLoader>();
        services.TryAddSingleton(sp => new MainViewModel(
            sp.GetRequiredService<LocalAccountStore>(),
            sp.GetRequiredService<ClientConfig>(),
            sp.GetRequiredService<AppStartupOptions>(),
            sp.GetRequiredService<IUchatApiClientFactory>(),
            sp.GetRequiredService<ISseEventClientFactory>()));

        return services;
    }

    public static ServiceProvider BuildUchatServiceProvider(
        AppStartupOptions? options = null,
        Action<IServiceCollection>? configureOverrides = null)
    {
        var services = new ServiceCollection();
        services.AddUchatApp(options);
        configureOverrides?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true,
        });
    }
}
