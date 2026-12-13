using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using uchat_server.Infrastructure.Networking;

namespace uchat_server.Tests.Fixtures;

public sealed class UchatWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string TestBootstrapInviteCode = "TEST-BOOTSTRAP-CODE";
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"uchat_int_{Guid.NewGuid():N}.db");
    private readonly string _attachmentsPath = Path.Combine(Path.GetTempPath(), $"uchat_att_{Guid.NewGuid():N}");

    public IPushNotifier Notifier { get; } = Substitute.For<IPushNotifier>();

    public UchatWebApplicationFactory()
    {
        Environment.SetEnvironmentVariable("UCHAT_TEST_HOST", "1");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");
        builder.UseSetting("BootstrapInviteCode", TestBootstrapInviteCode);
        builder.UseSetting("Attachments:StoragePath", _attachmentsPath);

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPushNotifier>();
            services.AddSingleton(Notifier);
        });
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }

        if (Directory.Exists(_attachmentsPath))
        {
            Directory.Delete(_attachmentsPath, recursive: true);
        }
    }
}
