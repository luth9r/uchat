using Avalonia.Media.Imaging;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Services;

internal sealed class AttachmentPreviewLoader
{
    private readonly HashSet<Guid> _loadingIds = [];

    public async Task LoadPreviewAsync(
        UchatApiClient apiClient,
        byte[] sharedKey,
        MessageItemViewModel message,
        CancellationToken ct = default)
    {
        if (!message.IsImageAttachment ||
            message.HasAttachmentPreview ||
            !message.AttachmentId.HasValue ||
            message.AttachmentSizeBytes > ProtocolLimits.AutoPreviewMaxBytes)
        {
            return;
        }

        var attachmentId = message.AttachmentId.Value;
        if (!_loadingIds.Add(attachmentId))
        {
            return;
        }

        try
        {
            var result = await AttachmentTransferService.DownloadAndDecryptAsync(
                apiClient,
                attachmentId,
                sharedKey,
                ct);
            if (!result.IsSuccess || result.Value is null || message.IsDeleted)
            {
                return;
            }

            using var ms = new MemoryStream(result.Value);
            message.AttachmentPreviewBitmap = new Bitmap(ms);
        }
        catch (Exception)
        {
            // Ignore preview decode failures; the user can still download the file manually.
        }
        finally
        {
            _loadingIds.Remove(attachmentId);
        }
    }

    public void Clear() => _loadingIds.Clear();
}
