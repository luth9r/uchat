using System.Text.Json;
using System.Text.Json.Serialization;

namespace uchat.App.Services;

public sealed record AttachmentMetadata(
    Guid AttachmentId,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record StickerMetadata(
    string StickerId,
    string Emoji,
    string Label);

public sealed record ReplyMetadata(
    Guid MessageId,
    string SenderName,
    string PreviewText);

public static class MessagePayloadCodec
{
    private const int CurrentVersion = 1;
    private const string StickerKind = "sticker";
    private const string ReplyKind = "reply";

    private sealed record ReplyJson(
        [property: JsonPropertyName("id")] Guid MessageId,
        [property: JsonPropertyName("sn")] string SenderName,
        [property: JsonPropertyName("pt")] string PreviewText);

    private sealed record AttachmentEnvelope(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("t")] string Text,
        [property: JsonPropertyName("f")] string FileName,
        [property: JsonPropertyName("m")] string ContentType,
        [property: JsonPropertyName("s")] long SizeBytes,
        [property: JsonPropertyName("r")] ReplyJson? Reply = null);

    private sealed record StickerEnvelope(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("k")] string Kind,
        [property: JsonPropertyName("id")] string StickerId,
        [property: JsonPropertyName("e")] string Emoji,
        [property: JsonPropertyName("l")] string Label,
        [property: JsonPropertyName("r")] ReplyJson? Reply = null);

    private sealed record ReplyEnvelope(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("k")] string Kind,
        [property: JsonPropertyName("t")] string Text,
        [property: JsonPropertyName("r")] ReplyJson Reply);

    public static string Encode(string text, AttachmentMetadata? attachment, ReplyMetadata? reply = null)
    {
        var replyJson = ToReplyJson(reply);
        if (attachment is null)
        {
            if (replyJson is null)
            {
                return text;
            }

            return JsonSerializer.Serialize(new ReplyEnvelope(CurrentVersion, ReplyKind, text, replyJson));
        }

        var envelope = new AttachmentEnvelope(
            CurrentVersion,
            text,
            attachment.FileName,
            string.IsNullOrWhiteSpace(attachment.ContentType) ? "application/octet-stream" : attachment.ContentType,
            attachment.SizeBytes,
            replyJson);

        return JsonSerializer.Serialize(envelope);
    }

    public static string EncodeSticker(StickerItem sticker, ReplyMetadata? reply = null)
    {
        var envelope = new StickerEnvelope(
            CurrentVersion,
            StickerKind,
            sticker.Id,
            sticker.Emoji,
            sticker.Label,
            ToReplyJson(reply));

        return JsonSerializer.Serialize(envelope);
    }

    public static (string Text, AttachmentMetadata? Attachment) Decode(string decryptedContent, Guid? attachmentId)
    {
        var (text, attachment, _, _) = DecodeDetailed(decryptedContent, attachmentId);
        return (text, attachment);
    }

    public static (string Text, AttachmentMetadata? Attachment, StickerMetadata? Sticker, ReplyMetadata? Reply) DecodeDetailed(
        string decryptedContent,
        Guid? attachmentId)
    {
        if (!attachmentId.HasValue)
        {
            if (!string.IsNullOrWhiteSpace(decryptedContent) && decryptedContent.TrimStart().StartsWith('{'))
            {
                try
                {
                    using var doc = JsonDocument.Parse(decryptedContent);
                    if (doc.RootElement.TryGetProperty("k", out var kindProp))
                    {
                        var kind = kindProp.GetString();
                        if (kind == StickerKind)
                        {
                            var sticker = JsonSerializer.Deserialize<StickerEnvelope>(decryptedContent);
                            if (sticker is { Version: CurrentVersion } &&
                                !string.IsNullOrWhiteSpace(sticker.StickerId) &&
                                !string.IsNullOrWhiteSpace(sticker.Emoji))
                            {
                                var label = string.IsNullOrWhiteSpace(sticker.Label) ? sticker.StickerId : sticker.Label;
                                return (
                                    $"{sticker.Emoji} {label}",
                                    null,
                                    new StickerMetadata(sticker.StickerId, sticker.Emoji, label),
                                    FromReplyJson(sticker.Reply));
                            }
                        }
                        else if (kind == ReplyKind)
                        {
                            var replyEnv = JsonSerializer.Deserialize<ReplyEnvelope>(decryptedContent);
                            if (replyEnv is { Version: CurrentVersion } && replyEnv.Reply is not null)
                            {
                                return (
                                    replyEnv.Text ?? string.Empty,
                                    null,
                                    null,
                                    FromReplyJson(replyEnv.Reply));
                            }
                        }
                    }
                }
                catch (JsonException)
                {
                    // Fall back to plain text.
                }
            }

            return (decryptedContent, null, null, null);
        }

        if (!string.IsNullOrWhiteSpace(decryptedContent) && decryptedContent.TrimStart().StartsWith('{'))
        {
            try
            {
                var envelope = JsonSerializer.Deserialize<AttachmentEnvelope>(decryptedContent);
                if (envelope is { Version: CurrentVersion } && !string.IsNullOrWhiteSpace(envelope.FileName))
                {
                    return (
                        envelope.Text ?? string.Empty,
                        new AttachmentMetadata(
                            attachmentId.Value,
                            envelope.FileName,
                            string.IsNullOrWhiteSpace(envelope.ContentType)
                                ? "application/octet-stream"
                                : envelope.ContentType,
                            Math.Max(0, envelope.SizeBytes)),
                        null,
                        FromReplyJson(envelope.Reply));
                }
            }
            catch (JsonException)
            {
                // Fall back to treating decrypted content as plain caption text.
            }
        }

        return (
            decryptedContent,
            new AttachmentMetadata(attachmentId.Value, "attachment.bin", "application/octet-stream", 0),
            null,
            null);
    }

    private static ReplyJson? ToReplyJson(ReplyMetadata? reply) =>
        reply is null
            ? null
            : new ReplyJson(
                reply.MessageId,
                reply.SenderName,
                reply.PreviewText.Length > 120 ? reply.PreviewText[..120] + "..." : reply.PreviewText);

    private static ReplyMetadata? FromReplyJson(ReplyJson? reply) =>
        reply is null || reply.MessageId == Guid.Empty
            ? null
            : new ReplyMetadata(reply.MessageId, reply.SenderName ?? "Message", reply.PreviewText ?? string.Empty);
}
