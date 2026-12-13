using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using uchat.Contracts;
using uchat_server.Domain.Users;
using uchat_server.Infrastructure.Persistence;
using uchat_server.Tests.Fixtures;

namespace uchat_server.Tests.Integration;

public sealed class AttachmentEndpointsTests(UchatWebApplicationFactory factory)
    : IClassFixture<UchatWebApplicationFactory>
{
    [Fact]
    public async Task PresignedUploadSendDownloadAndDelete_EndToEnd_Works()
    {
        var (chatId, aliceToken, bobToken) = await SeedChatWithTokensAsync();
        var payloadBytes = "fake-encrypted-video-or-photo-payload"u8.ToArray();

        using var aliceClient = CreateAuthorizedClient(aliceToken);
        var uploadGrant = await RequestUploadGrantAsync(aliceClient, chatId, payloadBytes.Length);

        using var rawBlobClient = factory.CreateClient();
        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, payloadBytes))
            .ShouldBe(HttpStatusCode.NoContent);

        var sendResponse = await aliceClient.PostAsJsonAsync(
            ApiRoutes.Chats.Messages(chatId),
            new SendMessageRequest("encrypted-media-metadata", uploadGrant.AttachmentId));
        sendResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        var sent = (await sendResponse.Content.ReadFromJsonAsync<SendMessageResponse>())!;

        using var bobClient = CreateAuthorizedClient(bobToken);
        var messages = await bobClient.GetFromJsonAsync<GetChatMessagesResponse>(
            ApiRoutes.Chats.Messages(chatId, null, 20));
        messages.ShouldNotBeNull();
        messages.Items.ShouldContain(m => m.MessageId == sent.MessageId && m.AttachmentId == uploadGrant.AttachmentId);

        var downloadGrant = await bobClient.GetFromJsonAsync<GetAttachmentDownloadUrlResponse>(
            ApiRoutes.Attachments.ById(uploadGrant.AttachmentId));
        downloadGrant.ShouldNotBeNull();

        var downloadedBytes = await rawBlobClient.GetByteArrayAsync(downloadGrant.DownloadUrl);
        downloadedBytes.ShouldBe(payloadBytes);

        var deleteResponse = await aliceClient.DeleteAsync(ApiRoutes.Messages.ById(sent.MessageId));
        deleteResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterDelete = await bobClient.GetAsync(ApiRoutes.Attachments.ById(uploadGrant.AttachmentId));
        afterDelete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BlobDownload_WithRangeHeader_Returns206PartialContent()
    {
        var (chatId, aliceToken, bobToken) = await SeedChatWithTokensAsync();
        var payloadBytes = "0123456789abcdef"u8.ToArray();

        using var aliceClient = CreateAuthorizedClient(aliceToken);
        var uploadGrant = await RequestUploadGrantAsync(aliceClient, chatId, payloadBytes.Length);

        using var rawBlobClient = factory.CreateClient();
        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, payloadBytes))
            .ShouldBe(HttpStatusCode.NoContent);

        using var bobClient = CreateAuthorizedClient(bobToken);
        var downloadGrant = (await bobClient.GetFromJsonAsync<GetAttachmentDownloadUrlResponse>(
            ApiRoutes.Attachments.ById(uploadGrant.AttachmentId)))!;

        using var rangeRequest = new HttpRequestMessage(HttpMethod.Get, downloadGrant.DownloadUrl);
        rangeRequest.Headers.Range = new RangeHeaderValue(0, 3);
        var rangeResponse = await rawBlobClient.SendAsync(rangeRequest);

        rangeResponse.StatusCode.ShouldBe(HttpStatusCode.PartialContent);
        (await rangeResponse.Content.ReadAsByteArrayAsync()).ShouldBe(payloadBytes[..4]);
    }

    [Fact]
    public async Task BlobEndpoints_WithTamperedSignatures_Returns403Forbidden()
    {
        var (chatId, aliceToken, _) = await SeedChatWithTokensAsync();
        var payloadBytes = "secret-bytes"u8.ToArray();

        using var aliceClient = CreateAuthorizedClient(aliceToken);
        var uploadGrant = await RequestUploadGrantAsync(aliceClient, chatId, payloadBytes.Length);

        using var rawBlobClient = factory.CreateClient();
        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl + "tamper", payloadBytes))
            .ShouldBe(HttpStatusCode.Forbidden);

        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, payloadBytes))
            .ShouldBe(HttpStatusCode.NoContent);

        var downloadGrant = (await aliceClient.GetFromJsonAsync<GetAttachmentDownloadUrlResponse>(
            ApiRoutes.Attachments.ById(uploadGrant.AttachmentId)))!;

        var tamperedDownload = await rawBlobClient.GetAsync(downloadGrant.DownloadUrl + "tamper");
        tamperedDownload.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetDownloadUrl_ByNonMember_Returns403Forbidden()
    {
        var (chatId, aliceToken, _) = await SeedChatWithTokensAsync();
        var outsiderToken = IssueToken(Guid.NewGuid());
        var payloadBytes = "private-photo"u8.ToArray();

        using var aliceClient = CreateAuthorizedClient(aliceToken);
        var uploadGrant = await RequestUploadGrantAsync(aliceClient, chatId, payloadBytes.Length);

        using var rawBlobClient = factory.CreateClient();
        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, payloadBytes))
            .ShouldBe(HttpStatusCode.NoContent);

        using var outsiderClient = CreateAuthorizedClient(outsiderToken);
        var response = await outsiderClient.GetAsync(ApiRoutes.Attachments.ById(uploadGrant.AttachmentId));
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BlobUploadEndpoint_EmptyOrOversizedPayload_Returns400And413()
    {
        var (chatId, aliceToken, _) = await SeedChatWithTokensAsync();
        using var aliceClient = CreateAuthorizedClient(aliceToken);
        var uploadGrant = await RequestUploadGrantAsync(aliceClient, chatId, maxSizeBytes: 4);

        using var rawBlobClient = factory.CreateClient();

        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, []))
            .ShouldBe(HttpStatusCode.BadRequest);

        (await UploadBlobAsync(rawBlobClient, uploadGrant.UploadUrl, [1, 2, 3, 4, 5]))
            .ShouldBe(HttpStatusCode.RequestEntityTooLarge);
    }

    private async Task<(Guid ChatId, string AliceToken, string BobToken)> SeedChatWithTokensAsync()
    {
        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();
        var chat = TestFakers.CreateChat(alice, bob);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sessionStore = scope.ServiceProvider.GetRequiredService<ISessionStore>();

        db.Chats.Add(chat);
        await db.SaveChangesAsync();

        return (chat.Id, sessionStore.IssueSession(alice), sessionStore.IssueSession(bob));
    }

    private string IssueToken(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ISessionStore>().IssueSession(userId);
    }

    private HttpClient CreateAuthorizedClient(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<RequestAttachmentUploadResponse> RequestUploadGrantAsync(
        HttpClient client,
        Guid chatId,
        long maxSizeBytes)
    {
        var response = await client.PostAsJsonAsync(
            ApiRoutes.Chats.Attachments(chatId),
            new RequestAttachmentUploadRequest(maxSizeBytes, "application/octet-stream"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<RequestAttachmentUploadResponse>())!;
    }

    private static async Task<HttpStatusCode> UploadBlobAsync(
        HttpClient rawClient,
        string uploadUrl,
        byte[] payload)
    {
        using var content = new ByteArrayContent(payload);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var response = await rawClient.PutAsync(uploadUrl, content);
        return response.StatusCode;
    }
}
