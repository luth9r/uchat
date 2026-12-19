using System.Net;
using System.Security.Cryptography;
using uchat.App.Services;
using uchat.App.Services.Crypto;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests.TestSupport;

internal sealed class MainViewModelTestHarness : IAsyncDisposable
{
    private readonly List<IDisposable> _disposables = [];

    private MainViewModelTestHarness(
        TempDirectoryScope tempDir,
        LocalAccountStore store,
        FakeHttpRouter router,
        HybridKeyPair peerKeyPair,
        MainViewModel viewModel,
        Guid userId,
        Guid peerId,
        Guid chatId,
        string ownPublicKey,
        string peerPublicKey,
        byte[] sharedKey)
    {
        TempDir = tempDir;
        Store = store;
        Router = router;
        PeerKeyPair = peerKeyPair;
        ViewModel = viewModel;
        UserId = userId;
        PeerId = peerId;
        ChatId = chatId;
        OwnPublicKey = ownPublicKey;
        PeerPublicKey = peerPublicKey;
        SharedKey = sharedKey;
    }

    public TempDirectoryScope TempDir { get; }
    public LocalAccountStore Store { get; }
    public FakeHttpRouter Router { get; }
    public HybridKeyPair PeerKeyPair { get; }
    public MainViewModel ViewModel { get; }
    public Guid UserId { get; }
    public Guid PeerId { get; }
    public Guid ChatId { get; }
    public string OwnPublicKey { get; }
    public string PeerPublicKey { get; }
    public byte[] SharedKey { get; }

    public string EncryptFromPeer(string plaintext) =>
        E2ECryptoService.EncryptMessage(plaintext, SharedKey);

    public string DecryptForPeer(string ciphertext) =>
        E2ECryptoService.DecryptMessage(ciphertext, SharedKey);

    public static MainViewModelTestHarness CreateUnauthenticated(
        string? initialServerUrl = null,
        Action<LocalAccountStore>? seedStore = null,
        Action<FakeHttpRouter>? configureRoutes = null,
        Func<string, string, HttpMessageHandler>? sseHandlerFactory = null)
    {
        var tempDir = new TempDirectoryScope();
        var (peerKeyPair, peerPub, _) = E2ECryptoService.CreateAccountKeys("PeerPass!1");
        var router = new FakeHttpRouter();
        var disposables = new List<IDisposable>();

        configureRoutes?.Invoke(router);

        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        seedStore?.Invoke(store);

        var vm = BuildViewModel(store, initialServerUrl, router, sseHandlerFactory, disposables);
        var sharedKey = E2ECryptoService.DeriveEcdhFallbackKey(peerKeyPair, peerPub);
        var harness = new MainViewModelTestHarness(
            tempDir,
            store,
            router,
            peerKeyPair,
            vm,
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            ownPublicKey: peerPub,
            peerPublicKey: peerPub,
            sharedKey: sharedKey);
        harness._disposables.AddRange(disposables);
        return harness;
    }

    public static async Task<MainViewModelTestHarness> CreateAuthenticatedAsync(
        string password = "MasterPass!1",
        Action<MainViewModelTestHarness>? configureRoutes = null,
        Func<string, string, HttpMessageHandler>? sseHandlerFactory = null,
        IReadOnlyList<ChatDto>? extraChats = null,
        Action<LocalAccountStore>? seedStore = null)
    {
        var tempDir = new TempDirectoryScope();
        var userId = Guid.NewGuid();
        var peerId = Guid.NewGuid();
        var chatId = Guid.NewGuid();

        var (ownKeyPair, ownPublicKey, encryptedPrivateKey) = E2ECryptoService.CreateAccountKeys(password);
        using (ownKeyPair) { }

        var (peerKeyPair, peerPublicKey, _) = E2ECryptoService.CreateAccountKeys("PeerPass!1");
        var (sharedKey, keyExchangePayload) = E2ECryptoService.EstablishHybridChatKey(peerKeyPair, ownPublicKey);

        var router = new FakeHttpRouter();
        var chats = new List<ChatDto> { new(chatId, peerId, peerPublicKey, DateTime.UtcNow, peerId, keyExchangePayload) };
        if (extraChats is not null)
        {
            chats.AddRange(extraChats);
        }

        router.Map(
            HttpMethod.Post,
            ApiRoutes.Auth.Login,
            _ => TestHttp.Json(HttpStatusCode.OK, new AuthResponse(userId, "initial-token", ownPublicKey, encryptedPrivateKey)));
        router.Map(HttpMethod.Post, ApiRoutes.Auth.Logout, _ => TestHttp.Empty(HttpStatusCode.NoContent));
        router.Map(HttpMethod.Get, ApiRoutes.Chats.List, _ => TestHttp.Json(HttpStatusCode.OK, chats));
        router.Map(
            HttpMethod.Get,
            ApiRoutes.Chats.Messages(chatId),
            _ => TestHttp.Json(HttpStatusCode.OK, new GetChatMessagesResponse([], null, false)));

        if (extraChats is not null)
        {
            foreach (var extra in extraChats)
            {
                router.Map(
                    HttpMethod.Get,
                    ApiRoutes.Chats.Messages(extra.ChatId),
                    _ => TestHttp.Json(HttpStatusCode.OK, new GetChatMessagesResponse([], null, false)));
            }
        }

        var store = new LocalAccountStore(tempDir.FilePath("profile.json"));
        seedStore?.Invoke(store);

        var disposables = new List<IDisposable>();
        var vm = BuildViewModel(store, "http://127.0.0.1:5000", router, sseHandlerFactory, disposables);
        var harness = new MainViewModelTestHarness(
            tempDir,
            store,
            router,
            peerKeyPair,
            vm,
            userId,
            peerId,
            chatId,
            ownPublicKey,
            peerPublicKey,
            sharedKey);
        harness._disposables.AddRange(disposables);

        configureRoutes?.Invoke(harness);

        vm.UserIdInput = userId.ToString();
        vm.MasterPasswordInput = password;
        await vm.SubmitAuthCommand.ExecuteAsync(null);
        return harness;
    }

    private static MainViewModel BuildViewModel(
        LocalAccountStore store,
        string? initialServerUrl,
        FakeHttpRouter router,
        Func<string, string, HttpMessageHandler>? sseHandlerFactory,
        List<IDisposable> disposables) =>
        new(
            store,
            initialServerUrl: initialServerUrl,
            apiClientFactory: url =>
            {
                var handler = router.BuildHandler();
                var http = new HttpClient(handler)
                {
                    BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                };
                disposables.Add(http);
                disposables.Add(handler);
                return new UchatApiClient(http, ownsHttpClient: false);
            },
            sseClientFactory: (url, token) =>
            {
                var handler = sseHandlerFactory?.Invoke(url, token) ?? new HangingHttpMessageHandler();
                var http = new HttpClient(handler)
                {
                    BaseAddress = new Uri(url.TrimEnd('/') + "/"),
                    Timeout = Timeout.InfiniteTimeSpan,
                };
                disposables.Add(http);
                disposables.Add(handler);
                return new SseEventClient(http, token, ownsHttpClient: false);
            });

    public async ValueTask DisposeAsync()
    {
        await ViewModel.DisposeAsync();
        foreach (var disposable in _disposables)
        {
            disposable.Dispose();
        }

        PeerKeyPair.Dispose();
        TempDir.Dispose();
    }
}
