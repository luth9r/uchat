using JasperFx.Resources;
using Scalar.AspNetCore;
using uchat_blob;
using uchat_server.Domain.Common;
using uchat_server.Features;
using uchat_server.Infrastructure;
using uchat_server.Infrastructure.Daemon;
using Wolverine;
using Wolverine.EntityFrameworkCore;
using Wolverine.FluentValidation;
using Wolverine.Sqlite;

var isTestHost = Environment.GetEnvironmentVariable("UCHAT_TEST_HOST") == "1";
var port = 0;

if (!isTestHost)
{
    if (!DaemonLauncher.TryParsePort(args, out port))
    {
        Console.Error.WriteLine("Usage: uchat_server <port>");
        return 1;
    }

    if (!DaemonLauncher.ShouldRunHost(args, port))
    {
        return 0;
    }
}

var builder = WebApplication.CreateBuilder(args);
var connectionString = DependencyInjection.GetSqliteConnectionString(builder.Configuration);

if (!isTestHost)
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

builder.Host.UseWolverine(opts =>
{
    opts.PersistMessagesWithSqlite(connectionString);
    opts.UseEntityFrameworkCoreTransactions();
    opts.PublishDomainEventsFromEntityFrameworkCore<Entity>(e => e.DomainEvents);
    opts.UseFluentValidation();
    opts.Policies.AutoApplyTransactions();
    opts.Services.AddResourceSetupOnStartup();
});

builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();
await app.InitializeDatabaseAsync();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi();
app.MapScalarApiReference();
app.MapUchatBlobEndpoints();
app.MapEndpoints();

await app.RunAsync();
return 0;

namespace uchat_server
{
    public partial class Program;
}
