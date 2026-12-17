using System.Security.Cryptography;
using uchat.App.Models;
using uchat.Contracts;

namespace uchat.App.Services;

public static class AttachmentTransferService
{
    public const long MaxEncryptedAttachmentBytes = ProtocolLimits.AttachmentMaxBytes;
    public const long MaxPlaintextAttachmentBytes = ProtocolLimits.AttachmentMaxPlaintextBytes;

    public static async Task<ApiResult<AttachmentMetadata>> UploadEncryptedAsync(
        UchatApiClient apiClient,
        Guid chatId,
        byte[] sharedKey,
        string fileName,
        string contentType,
        byte[] plaintextBytes,
        CancellationToken ct = default)
    {
        if (plaintextBytes.Length == 0)
        {
            return ApiResult.Failure<AttachmentMetadata>("Cannot upload an empty file.");
        }

        var encryptedBytes = E2ECryptoService.EncryptBytes(plaintextBytes, sharedKey);
        if (encryptedBytes.LongLength > MaxEncryptedAttachmentBytes)
        {
            return ApiResult.Failure<AttachmentMetadata>("Encrypted attachment exceeds the 50 MB limit.");
        }

        var grantResult = await apiClient.RequestAttachmentUploadAsync(
            chatId,
            encryptedBytes.LongLength,
            "application/octet-stream",
            ct);
        if (!grantResult.IsSuccess || grantResult.Value is null)
        {
            return ApiResult.Failure<AttachmentMetadata>(grantResult.ErrorMessage ?? "Failed to request upload URL.");
        }

        var uploadResult = await apiClient.UploadBlobAsync(grantResult.Value.UploadUrl, encryptedBytes, ct);
        if (!uploadResult.IsSuccess)
        {
            return ApiResult.Failure<AttachmentMetadata>(uploadResult.ErrorMessage ?? "Failed to upload encrypted file.");
        }

        var safeFileName = string.IsNullOrWhiteSpace(fileName) ? "attachment.bin" : Path.GetFileName(fileName);
        var safeContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;

        return ApiResult.Success(new AttachmentMetadata(
            grantResult.Value.AttachmentId,
            safeFileName,
            safeContentType,
            plaintextBytes.LongLength));
    }

    public static async Task<ApiResult<byte[]>> DownloadAndDecryptAsync(
        UchatApiClient apiClient,
        Guid attachmentId,
        byte[] sharedKey,
        CancellationToken ct = default)
    {
        var grantResult = await apiClient.GetAttachmentDownloadUrlAsync(attachmentId, ct);
        if (!grantResult.IsSuccess || grantResult.Value is null)
        {
            return ApiResult.Failure<byte[]>(grantResult.ErrorMessage ?? "Failed to request download URL.");
        }

        var downloadResult = await apiClient.DownloadBlobAsync(grantResult.Value.DownloadUrl, ct);
        if (!downloadResult.IsSuccess || downloadResult.Value is null)
        {
            return ApiResult.Failure<byte[]>(downloadResult.ErrorMessage ?? "Failed to download encrypted file.");
        }

        try
        {
            var plaintext = E2ECryptoService.DecryptBytes(downloadResult.Value, sharedKey);
            return ApiResult.Success(plaintext);
        }
        catch (CryptographicException)
        {
            return ApiResult.Failure<byte[]>("Unable to decrypt attachment with the current chat key.");
        }
    }
}
