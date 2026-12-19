using uchat.App.ViewModels;

namespace uchat.App.Services;

public enum ContactMediaFilter
{
    All = 0,
    Photos = 1,
    Gifs = 2,
    Videos = 3,
    Audio = 4,
    OtherFiles = 5,
    Stickers = 6,
}

internal static class MessageFilterService
{
    public static IEnumerable<MessageItemViewModel> FilterBySearchQuery(
        IEnumerable<MessageItemViewModel> messages,
        string? rawQuery)
    {
        var query = rawQuery?.Trim();
        if (string.IsNullOrEmpty(query))
        {
            return [];
        }

        return messages.Where(msg =>
            !msg.IsDeleted &&
            $"{msg.PreviewSummaryText} {msg.AttachmentFileName}"
                .Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    public static IEnumerable<MessageItemViewModel> FilterForContactPanel(
        IEnumerable<MessageItemViewModel> messages,
        bool showOnlyPeerMessages,
        int mediaFilterIndex)
    {
        var filter = Enum.IsDefined(typeof(ContactMediaFilter), mediaFilterIndex)
            ? (ContactMediaFilter)mediaFilterIndex
            : ContactMediaFilter.All;

        return messages
            .Where(m => !m.IsDeleted && (!showOnlyPeerMessages || !m.IsMine) && MatchesMediaFilter(m, filter))
            .Reverse();
    }

    public static bool MatchesMediaFilter(MessageItemViewModel msg, ContactMediaFilter filter) =>
        filter switch
        {
            ContactMediaFilter.Photos => msg.IsPhotoAttachment,
            ContactMediaFilter.Gifs => msg.IsGifAttachment,
            ContactMediaFilter.Videos => msg.IsVideoAttachment,
            ContactMediaFilter.Audio => msg.IsAudioAttachment,
            ContactMediaFilter.OtherFiles => msg.IsOtherFileAttachment,
            ContactMediaFilter.Stickers => msg.IsSticker,
            _ => true,
        };
}
