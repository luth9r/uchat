namespace uchat.Contracts;

/// <summary>
/// Single source of truth for protocol, domain, and transfer size limits shared across
/// <c>uchat_server</c>, <c>uchat_blob</c>, and <c>uchat.App</c>.
/// </summary>
public static class ProtocolLimits
{
    public const long BytesPerMegabyte = 1024L * 1024;

    // Auth & crypto envelope limits
    public const int ClientAuthHashMinLength = 8;
    public const int PasswordHashMaxLength = 256;
    public const int PublicKeyMaxLength = 4096;
    public const int EncryptedPrivateKeyMaxLength = 8192;
    public const int KeyExchangePayloadMaxLength = 8192;
    public const int InviteCodeMaxLength = 64;

    // Messaging & history pagination limits
    public const int MessageMaxLength = 4096;
    public const int DefaultHistoryPageSize = 50;
    public const int MaxHistoryPageSize = 100;

    // Attachment & blob transfer limits
    public const int AttachmentContentTypeMaxLength = 128;
    public const int AttachmentEncryptionOverheadBytes = 28; // 12-byte AES-GCM nonce + 16-byte tag
    public const long AttachmentMaxBytes = 50L * BytesPerMegabyte;
    public const long AttachmentMaxPlaintextBytes = AttachmentMaxBytes - AttachmentEncryptionOverheadBytes;
    public const long BlobUploadRequestMaxBytes = AttachmentMaxBytes + BytesPerMegabyte;
    public const long AutoPreviewMaxBytes = 10L * BytesPerMegabyte;
}
