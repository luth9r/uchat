using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    [ObservableProperty]
    private bool _showRawCiphertext;

    [ObservableProperty]
    private bool _isEncryptionDemoOpen;

    [ObservableProperty]
    private string _demoPlaintext = "Hello, quantum-safe world!";

    [ObservableProperty]
    private string _demoOwnPublicKeyFingerprint = "—";

    [ObservableProperty]
    private string _demoPeerPublicKeyFingerprint = "—";

    [ObservableProperty]
    private string _demoSafetyNumberHex = "---- ---- ---- ----";

    [ObservableProperty]
    private string _demoSafetyNumberEmojis = "🔒 🔒 🔒 🔒";

    [ObservableProperty]
    private string _demoNonceHex = "—";

    [ObservableProperty]
    private string _demoTagHex = "—";

    [ObservableProperty]
    private string _demoWireBase64 = string.Empty;

    [ObservableProperty]
    private string _demoDecryptedOutput = string.Empty;

    [ObservableProperty]
    private string _demoByteSummary = string.Empty;

    partial void OnShowRawCiphertextChanged(bool value)
    {
        foreach (var chat in Chats)
        {
            foreach (var msg in chat.Messages)
            {
                msg.ShowRawCiphertext = value;
            }
        }
    }

    [RelayCommand]
    private void OpenEncryptionDemo()
    {
        if (SelectedChat is null)
        {
            return;
        }

        DemoOwnPublicKeyFingerprint = _ownKeyPair is not null
            ? E2ECryptoService.ComputeKeyFingerprint(_ownKeyPair.ExportPublicKeyBase64())
            : "—";
        DemoPeerPublicKeyFingerprint = SelectedChat.PeerKeyFingerprint;
        DemoSafetyNumberHex = SelectedChat.SafetyNumberHex;
        DemoSafetyNumberEmojis = SelectedChat.SafetyNumberEmojis;

        var lastTextMessage = SelectedChat.Messages.LastOrDefault(m => !m.IsDeleted && m.HasText);
        if (lastTextMessage is not null)
        {
            DemoPlaintext = lastTextMessage.Text;
        }

        RunLiveEncryptionDemo();
        IsEncryptionDemoOpen = true;
    }

    [RelayCommand]
    private void CloseEncryptionDemo() => IsEncryptionDemoOpen = false;

    [RelayCommand]
    private void RunLiveEncryptionDemo()
    {
        if (SelectedChat is null)
        {
            return;
        }

        var input = string.IsNullOrEmpty(DemoPlaintext) ? "Hello, quantum-safe world!" : DemoPlaintext;
        var encrypted = E2ECryptoService.EncryptMessage(input, SelectedChat.SharedKey);
        var (nonceHex, tagHex, _, totalBytes) = E2ECryptoService.InspectWirePayload(encrypted);
        var decrypted = E2ECryptoService.DecryptMessage(encrypted, SelectedChat.SharedKey);

        DemoNonceHex = nonceHex;
        DemoTagHex = tagHex;
        DemoWireBase64 = encrypted;
        DemoDecryptedOutput = decrypted;
        DemoByteSummary = string.Create(
            CultureInfo.InvariantCulture,
            $"12 B nonce + 16 B GCM tag + {Math.Max(0, totalBytes - 28)} B ciphertext = {totalBytes} B sent to server");
    }
}
