using System.Globalization;
using Avalonia.Layout;
using Avalonia.Media;
using Shouldly;
using uchat.App.Tests.TestSupport;
using uchat.App.ViewModels;
using uchat.Contracts;

namespace uchat.App.Tests;

public sealed class ChatModelsTests
{
    private const double ActiveTextOpacity = 1.0;
    private const double DeletedTextOpacity = 0.56;
    private const int SharedKeyBytes = 32;

    [Fact]
    public void MessageItemViewModel_OwnActiveMessage_AlignsRightAndAllowsModification()
    {
        var message = CreateMessage(isMine: true, isEdited: false, isDeleted: false);

        message.BubbleAlignment.ShouldBe(HorizontalAlignment.Right, "Own messages should align right.");
        message.CanModify.ShouldBeTrue("Own non-deleted messages should be editable/deletable.");
        message.ShowActions.ShouldBeTrue("Own active message outside edit mode should allow actions.");
        message.ShowMenuButton.ShouldBeTrue("Active messages outside edit mode should show the context menu trigger.");
        message.IsNotEditing.ShouldBeTrue("Message should not start in edit mode.");
        message.IsNotDeleted.ShouldBeTrue("Active message should report IsNotDeleted.");
        message.TextOpacity.ShouldBe(ActiveTextOpacity, "Active message text opacity should be 1.0.");
        message.TextFontStyle.ShouldBe(FontStyle.Normal, "Active message font style should be normal.");
    }

    [Fact]
    public void MessageItemViewModel_PeerActiveMessage_AlignsLeftAndDisallowsModification()
    {
        var message = CreateMessage(isMine: false, isEdited: true, isDeleted: false);

        message.BubbleAlignment.ShouldBe(HorizontalAlignment.Left, "Peer messages should align left.");
        message.CanModify.ShouldBeFalse("Peer messages must not be modifiable.");
        message.ShowActions.ShouldBeFalse("Peer messages must not show edit/delete actions.");
        message.ShowMenuButton.ShouldBeTrue("Peer messages should still allow copy via menu.");
    }

    [Fact]
    public void MessageItemViewModel_ConstructedAsDeleted_UsesDeletedPlaceholderAndDisablesActions()
    {
        var message = CreateMessage(text: "Sensitive secret", isMine: true, isEdited: false, isDeleted: true);

        message.Text.ShouldBe("Message deleted", "Deleted message constructor should hide original plaintext.");
        message.CanModify.ShouldBeFalse("Deleted messages must not be modifiable.");
        message.ShowMenuButton.ShouldBeFalse("Deleted messages should hide the context menu trigger.");
        message.IsNotDeleted.ShouldBeFalse("Deleted flag should clear IsNotDeleted.");
        message.TextOpacity.ShouldBe(DeletedTextOpacity, "Deleted message opacity should use dimmed constant.");
        message.TextFontStyle.ShouldBe(FontStyle.Italic, "Deleted message text should use italic style.");
    }

    [Fact]
    public void MessageItemViewModel_EnteringEditMode_HidesActionsAndRaisesDependentNotifications()
    {
        var message = CreateMessage(isMine: true, isEdited: false, isDeleted: false);
        var changedProps = new List<string?>();
        message.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        message.IsEditing = true;

        message.IsNotEditing.ShouldBeFalse("Editing state should invert IsNotEditing.");
        message.ShowActions.ShouldBeFalse("Inline actions should hide while editing.");
        message.ShowMenuButton.ShouldBeFalse("Menu trigger should hide while editing.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.IsNotEditing), "UI bindings depend on IsNotEditing notification.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.ShowActions), "UI bindings depend on ShowActions notification.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.ShowMenuButton), "UI bindings depend on ShowMenuButton notification.");
    }

    [Fact]
    public void MessageItemViewModel_MarkingDeleted_UpdatesStyleOpacityAndRaisesDependentNotifications()
    {
        var message = CreateMessage(isMine: true, isEdited: false, isDeleted: false);
        var changedProps = new List<string?>();
        message.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        message.IsDeleted = true;

        message.CanModify.ShouldBeFalse("Marking deleted should disable modification.");
        message.IsNotDeleted.ShouldBeFalse("Marking deleted should clear IsNotDeleted.");
        message.TextOpacity.ShouldBe(DeletedTextOpacity, "Marking deleted should dim text opacity.");
        message.TextFontStyle.ShouldBe(FontStyle.Italic, "Marking deleted should italicize text.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.CanModify), "CanModify change notification should fire.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.TextOpacity), "TextOpacity change notification should fire.");
        changedProps.ShouldContain(nameof(MessageItemViewModel.TextFontStyle), "TextFontStyle change notification should fire.");
    }

    [Fact]
    public void MessageItemViewModel_TimeText_FormatsUtcTimestampInLocalTime()
    {
        var utcTime = new DateTime(2026, 12, 1, 14, 35, 0, DateTimeKind.Utc);
        var local = DateTime.SpecifyKind(utcTime, DateTimeKind.Utc).ToLocalTime();
        var expected = $"{local.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture)} {local.ToString("HH:mm", CultureInfo.CurrentCulture)}";

        var message = CreateMessage(sentAtUtc: utcTime);

        message.TimeText.ShouldBe(expected);
        message.ExactTimeText.ShouldBe(local.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture));
    }

    [Fact]
    public void ChatItemViewModel_WithNoMessages_ShowsDefaultPreviewAndNewActivity()
    {
        var chat = CreateChat(lastMessageAtUtc: null);

        chat.LastMessagePreview.ShouldBe("No messages yet", "Empty chat should display default preview text.");
        chat.LastActivityText.ShouldBe("New", "Chat without timestamps should display 'New' activity label.");
    }

    [Fact]
    public void ChatItemViewModel_UpdatePreviewFromMessages_WithPeerMessage_ShowsTextAndUpdatesTimestamp()
    {
        var chat = CreateChat(lastMessageAtUtc: null);
        var sentAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        chat.Messages.Add(CreateMessage(text: "Hello!", sentAtUtc: sentAt, isMine: false));

        chat.UpdatePreviewFromMessages();

        chat.LastMessagePreview.ShouldBe("Hello!", "Peer latest message preview should omit 'You:' prefix.");
        chat.LastMessageAtUtc.ShouldBe(sentAt, "Preview update should adopt newer message timestamp.");
    }

    [Fact]
    public void ChatItemViewModel_UpdatePreviewFromMessages_WithOwnMessage_PrefixesPreviewWithYou()
    {
        var chat = CreateChat(lastMessageAtUtc: null);
        var sentAt = new DateTime(2026, 12, 1, 10, 5, 0, DateTimeKind.Utc);
        chat.Messages.Add(CreateMessage(text: "Reply", sentAtUtc: sentAt, isMine: true));

        chat.UpdatePreviewFromMessages();

        chat.LastMessagePreview.ShouldBe("You: Reply", "Own latest message preview should include 'You:' prefix.");
        chat.LastMessageAtUtc.ShouldBe(sentAt, "Preview update should advance activity timestamp.");
    }

    [Fact]
    public void ChatItemViewModel_UpdatePreviewFromMessages_WithDeletedLatestMessage_ShowsDeletedPlaceholder()
    {
        var chat = CreateChat(lastMessageAtUtc: null);
        chat.Messages.Add(CreateMessage(text: "Old text", isMine: true, isDeleted: true));

        chat.UpdatePreviewFromMessages();

        chat.LastMessagePreview.ShouldBe("Message deleted");
    }

    [Fact]
    public void ChatItemViewModel_UpdatePreviewFromMessages_WithOlderTimestamp_PreservesNewerTimestamp()
    {
        var newerTimestamp = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var olderTimestamp = newerTimestamp.AddMinutes(-30);
        var chat = CreateChat(lastMessageAtUtc: newerTimestamp);
        chat.Messages.Add(CreateMessage(text: "Backfilled", sentAtUtc: olderTimestamp, isMine: false));

        chat.UpdatePreviewFromMessages();

        chat.LastMessageAtUtc.ShouldBe(newerTimestamp);
    }

    [Fact]
    public void ChatItemViewModel_ChangingDisplayName_UpdatesInitialsAndRaisesPropertyChanged()
    {
        var chat = CreateChat(displayName: "Alice");
        var changedProps = new List<string?>();
        chat.PropertyChanged += (_, e) => changedProps.Add(e.PropertyName);

        chat.DisplayName = "Bob Shadow";

        chat.Initials.ShouldBe("BS", "Updating display name should recompute initials.");
        changedProps.ShouldContain(nameof(ChatItemViewModel.Initials), "UI avatar bindings depend on Initials change notification.");
    }

    [Fact]
    public void ChatItemViewModel_LoadAvatar_WithMissingPath_LeavesHasAvatarImageFalse()
    {
        using var tempDir = new TempDirectoryScope();
        var chat = CreateChat(avatarPath: tempDir.FilePath("missing.png"));

        chat.HasAvatarImage.ShouldBeFalse("Missing avatar file should leave HasAvatarImage false.");
        chat.AvatarBitmap.ShouldBeNull("Missing avatar file should leave AvatarBitmap null.");
    }

    [Fact]
    public void ChatItemViewModel_LoadAvatar_WithCorruptedFile_LeavesHasAvatarImageFalse()
    {
        using var tempDir = new TempDirectoryScope();
        var corruptedPath = tempDir.FilePath("corrupted.png");
        File.WriteAllBytes(corruptedPath, [0x01, 0x02, 0x03, 0x04]);

        var chat = CreateChat(avatarPath: corruptedPath);

        chat.HasAvatarImage.ShouldBeFalse("Corrupted avatar file should leave HasAvatarImage false.");
        chat.AvatarBitmap.ShouldBeNull("Corrupted avatar file should leave AvatarBitmap null.");
    }

    [Fact]
    public void MessageItemViewModel_PeerAttachmentWithoutText_HidesCopyTextAndMenuButton()
    {
        var msg = new MessageItemViewModel(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Alice",
            string.Empty,
            DateTime.UtcNow,
            isMine: false,
            isEdited: false,
            isDeleted: false,
            attachmentId: Guid.NewGuid(),
            attachmentFileName: "file.bin",
            attachmentSizeBytes: 2300);

        msg.CanCopyText.ShouldBeFalse();
        msg.ShowMenuButton.ShouldBeFalse();
        msg.ShowTextBlock.ShouldBeFalse();
        msg.HasAttachment.ShouldBeTrue();
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "boundary")]
    public void MessageItemViewModel_TimeText_HandlesTodayAndYesterday()
    {
        var todayLocal = DateTime.Now.Date.AddHours(10).AddMinutes(15).AddSeconds(30);
        var yesterdayLocal = DateTime.Now.Date.AddDays(-1).AddHours(9).AddMinutes(5);

        var todayMsg = CreateMessage(text: "hi", sentAtUtc: todayLocal.ToUniversalTime(), isMine: false);
        var yesterdayMsg = CreateMessage(text: "hi", sentAtUtc: yesterdayLocal.ToUniversalTime(), isMine: false);

        todayMsg.TimeText.ShouldBe(todayLocal.ToString("HH:mm", CultureInfo.CurrentCulture));
        yesterdayMsg.TimeText.ShouldBe($"Yesterday {yesterdayLocal.ToString("HH:mm", CultureInfo.CurrentCulture)}");
    }

    [Fact]
    [Trait("Category", "positive")]
    public void MessageItemViewModel_SetReactions_UpdatesCollectionAndHasReactions()
    {
        var msg = CreateMessage(text: "hi", isMine: false);

        msg.HasReactions.ShouldBeFalse();

        msg.SetReactions([new MessageReactionDto("🔥", 2, true)]);

        msg.HasReactions.ShouldBeTrue();
        msg.Reactions.Count.ShouldBe(1);
        msg.Reactions[0].DisplayText.ShouldBe("🔥 2");
        msg.Reactions[0].ReactedByCurrentUser.ShouldBeTrue();
    }

    private static MessageItemViewModel CreateMessage(
        string text = "Hello",
        DateTime? sentAtUtc = null,
        bool isMine = true,
        bool isEdited = false,
        bool isDeleted = false) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            isMine ? "You" : "Alice",
            text,
            sentAtUtc ?? new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
            isMine,
            isEdited,
            isDeleted);

    private static ChatItemViewModel CreateChat(
        string displayName = "Alice",
        string? avatarPath = null,
        DateTime? lastMessageAtUtc = null) =>
        new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "peer-pub-key",
            new byte[SharedKeyBytes],
            displayName,
            avatarPath,
            lastMessageAtUtc);
}
