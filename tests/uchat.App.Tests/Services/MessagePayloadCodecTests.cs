using Shouldly;
using uchat.App.Services;

namespace uchat.App.Tests;

public sealed class MessagePayloadCodecTests
{
    [Fact]
    [Trait("Category", "positive")]
    public void MessagePayloadCodec_StickerRoundTrip_DecodesStickerMetadata()
    {
        var sticker = StickerCatalog.Stickers[0];
        var encoded = MessagePayloadCodec.EncodeSticker(sticker);

        var (text, attachment, decodedSticker, _) = MessagePayloadCodec.DecodeDetailed(encoded, attachmentId: null);

        attachment.ShouldBeNull();
        decodedSticker.ShouldNotBeNull();
        decodedSticker.StickerId.ShouldBe(sticker.Id);
        decodedSticker.Emoji.ShouldBe(sticker.Emoji);
        decodedSticker.Label.ShouldBe(sticker.Label);
        text.ShouldContain(sticker.Emoji);
    }

    [Fact]
    [Trait("Category", "positive")]
    public void MessagePayloadCodec_ReplyRoundTrip_DecodesReplyMetadata()
    {
        var targetId = Guid.NewGuid();
        var reply = new ReplyMetadata(targetId, "Alice", "Original message");
        var encoded = MessagePayloadCodec.Encode("My reply", attachment: null, reply);

        var (text, attachment, sticker, decodedReply) = MessagePayloadCodec.DecodeDetailed(encoded, attachmentId: null);

        text.ShouldBe("My reply");
        attachment.ShouldBeNull();
        sticker.ShouldBeNull();
        decodedReply.ShouldNotBeNull();
        decodedReply.MessageId.ShouldBe(targetId);
        decodedReply.SenderName.ShouldBe("Alice");
        decodedReply.PreviewText.ShouldBe("Original message");
    }
}
