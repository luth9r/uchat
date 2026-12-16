using FluentValidation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using uchat.Contracts;
using uchat_blob;
using uchat_server.Domain.Attachments;
using uchat_server.Domain.Invites;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Http;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Infrastructure.Security;
using Wolverine.EntityFrameworkCore;

namespace uchat_server.Infrastructure;

public static class DependencyInjection
{
    private const string DefaultConnectionString = "Data Source=uchat.db";
    private const string ConnectionStringName = "Default";

    public static string GetSqliteConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName) ?? DefaultConnectionString;

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = GetSqliteConnectionString(configuration);

        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IInviteStore, MemoryCacheInviteStore>();
        services.AddSingleton<ISessionStore, MemoryCacheSessionStore>();
        services.AddUchatBlob();
        services.AddSingleton<IAttachmentStore, BlobAttachmentStore>();
        services.AddHostedService<OrphanAttachmentCleanupService>();

        services.AddDbContextWithWolverineIntegration<AppDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddValidatorsFromAssemblyContaining<AppDbContext>();
        services.AddAuthentication(SessionTokenAuthenticationHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, SessionTokenAuthenticationHandler>(
                    SessionTokenAuthenticationHandler.SchemeName,
                    null);
        services.AddAuthorization();

        services.AddOpenApi(options =>
            options.AddDocumentTransformer<BearerSecuritySchemeTransformer>());
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddSingleton<SsePushNotifier>();
        services.AddSingleton<IPushNotifier>(sp => sp.GetRequiredService<SsePushNotifier>());

        return services;
    }

    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var inviteStore = scope.ServiceProvider.GetRequiredService<IInviteStore>();
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        await db.Database.MigrateAsync();
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");

        if (!await db.Users.AnyAsync())
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            var configuredCode = app.Configuration["BootstrapInviteCode"];
            var bootstrapInviteResult = string.IsNullOrWhiteSpace(configuredCode)
                ? Invite.Create(InviteType.Registration, issuerUserId: null, utcNow.AddDays(30), utcNow)
                : Invite.Create(configuredCode, InviteType.Registration, issuerUserId: null, utcNow.AddDays(30), utcNow);

            var bootstrapInvite = bootstrapInviteResult.Value;

            inviteStore.Store(bootstrapInvite);

            var inviteUri = $"uchat://invite/register/{bootstrapInvite.Code}";
            Console.WriteLine($"Initial registration invite code: {bootstrapInvite.Code}");
            Console.WriteLine($"Initial registration invite URI:  {inviteUri}");
            Console.WriteLine(RenderQrCode(inviteUri));
        }
    }

    private static string RenderQrCode(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        using var asciiQr = new AsciiQRCode(data);
        return asciiQr.GetGraphicSmall();
    }
}
