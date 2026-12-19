namespace uchat_server.Domain.Common;

public static class DomainConstraints
{
    public const int ClientAuthHashMinLength = 8;
    public const int PasswordHashMaxLength = 256;
    public const int PublicKeyMaxLength = 4096;
    public const int EncryptedPrivateKeyMaxLength = 8192;
    public const int KeyExchangePayloadMaxLength = 8192;
    public const int InviteCodeMaxLength = 64;
    public const int MessageMaxLength = 4096;
    public const int AttachmentContentTypeMaxLength = 128;
    public const long AttachmentMaxBytes = 50L * 1024 * 1024;
    public const int ReactionEmojiMaxLength = 16;
    public const int MaxDistinctReactionsPerMessage = 3;
}
