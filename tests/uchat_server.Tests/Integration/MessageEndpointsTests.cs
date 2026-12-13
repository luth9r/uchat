using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Users;
using uchat_server.Features.Messages;
using uchat_server.Infrastructure.Networking;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Integration;

public sealed class MessageEndpointsTests(UchatWebApplicationFactory factory)
    : IClassFixture<UchatWebApplicationFactory>
{
    [Fact]
    public async Task PostPutDeleteMessage_EndToEnd_PersistsToSqliteAndDispatchesOutboxNotifications()
    {
        var senderId = Guid.NewGuid();
        var chat = TestFakers.CreateChat(senderId, Guid.NewGuid());
        string sessionToken;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sessionStore = scope.ServiceProvider.GetRequiredService<ISessionStore>();

            db.Chats.Add(chat);
            await db.SaveChangesAsync();
            sessionToken = sessionStore.IssueSession(senderId);
        }

        factory.Notifier.ClearReceivedCalls();
        var allDispatched = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var dispatchedCount = 0;
        factory.Notifier
            .When(n => n.NotifyChatAsync(chat.Id, Arg.Any<string>(), Arg.Any<object>(), Arg.Any<CancellationToken>()))
            .Do(_ =>
            {
                if (Interlocked.Increment(ref dispatchedCount) >= 3)
                {
                    allDispatched.TrySetResult();
                }
            });

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessionToken);

        var postResponse = await client.PostAsJsonAsync(
            ApiRoutes.Chats.Messages(chat.Id),
            new SendMessageRequest(TestFakers.MessageContent()));

        postResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await postResponse.Content.ReadFromJsonAsync<SendMessageResponse>();
        created.ShouldNotBeNull();
        created.MessageId.ShouldNotBe(Guid.Empty);

        var putResponse = await client.PutAsJsonAsync(
            ApiRoutes.Messages.ById(created.MessageId),
            new EditMessageRequest(TestFakers.MessageContent()));
        putResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleteResponse = await client.DeleteAsync(ApiRoutes.Messages.ById(created.MessageId));
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await allDispatched.Task.WaitAsync(TimeSpan.FromSeconds(3));

        await factory.Notifier.Received(1).NotifyChatAsync(
            chat.Id,
            ChatEventTypes.MessageSent,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
        await factory.Notifier.Received(1).NotifyChatAsync(
            chat.Id,
            ChatEventTypes.MessageEdited,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
        await factory.Notifier.Received(1).NotifyChatAsync(
            chat.Id,
            ChatEventTypes.MessageDeleted,
            Arg.Any<object>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PostMessage_WithEmptyContent_Returns400ValidationProblem()
    {
        string sessionToken;
        using (var scope = factory.Services.CreateScope())
        {
            var sessionStore = scope.ServiceProvider.GetRequiredService<ISessionStore>();
            sessionToken = sessionStore.IssueSession(Guid.NewGuid());
        }

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sessionToken);

        var response = await client.PostAsJsonAsync(
            ApiRoutes.Chats.Messages(Guid.NewGuid()),
            new SendMessageRequest("   "));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostMessage_WithoutBearerToken_Returns401Unauthorized()
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync(
            ApiRoutes.Chats.Messages(Guid.NewGuid()),
            new SendMessageRequest(TestFakers.MessageContent()));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
