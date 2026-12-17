using CommunityToolkit.Mvvm.Input;
using uchat.App.Services;

namespace uchat.App.ViewModels;

public sealed partial class MainViewModel
{
    private Guid? _loadingSearchHistoryChatId;

    private async Task LoadRemainingHistoryForSearchAsync(ChatItemViewModel chat)
    {
        if (_loadingSearchHistoryChatId == chat.ChatId || !chat.HasMore)
        {
            return;
        }

        _loadingSearchHistoryChatId = chat.ChatId;
        IsLoadingSearchHistory = true;
        try
        {
            while (chat.HasMore && ReferenceEquals(SelectedChat, chat) && IsChatSearchOpen)
            {
                var before = chat.NextBeforeId;
                await LoadChatHistoryAsync(chat, before);
                if (chat.NextBeforeId == before)
                {
                    break;
                }
            }
        }
        finally
        {
            if (_loadingSearchHistoryChatId == chat.ChatId)
            {
                _loadingSearchHistoryChatId = null;
            }

            IsLoadingSearchHistory = false;
        }
    }

    [RelayCommand]
    private void ToggleChatSearch()
    {
        IsChatSearchOpen = !IsChatSearchOpen;
    }

    [RelayCommand]
    private void CloseChatSearch()
    {
        IsChatSearchOpen = false;
    }

    [RelayCommand]
    private void ToggleContactMessagesFilter()
    {
        ShowOnlyPeerMessages = !ShowOnlyPeerMessages;
    }

    public void JumpToMessageById(Guid? messageId)
    {
        if (!messageId.HasValue || SelectedChat is null)
        {
            return;
        }

        var target = SelectedChat.Messages.FirstOrDefault(m => m.MessageId == messageId.Value);
        if (target is not null)
        {
            JumpToMessage(target);
        }
    }

    [RelayCommand]
    private void JumpToMessage(MessageItemViewModel? message)
    {
        if (message is null || SelectedChat is null)
        {
            return;
        }

        foreach (var item in SelectedChat.Messages)
        {
            item.IsHighlighted = false;
        }

        message.IsHighlighted = true;
        ScrollToMessageRequested?.Invoke(message);
        _ = ClearHighlightAfterDelayAsync(message);
    }

    private static async Task ClearHighlightAfterDelayAsync(MessageItemViewModel message)
    {
        await Task.Delay(TimeSpan.FromSeconds(2.5));
        message.IsHighlighted = false;
    }

    private void RefreshChatSearch()
    {
        ChatSearchResults.Clear();
        if (SelectedChat is not null)
        {
            foreach (var msg in MessageFilterService.FilterBySearchQuery(SelectedChat.Messages, ChatSearchQuery))
            {
                ChatSearchResults.Add(msg);
            }
        }

        OnPropertyChanged(nameof(HasChatSearchResults));
        OnPropertyChanged(nameof(ChatSearchSummary));
    }

    private void RefreshContactMessages()
    {
        ContactMessages.Clear();
        if (SelectedChat is not null)
        {
            var items = MessageFilterService.FilterForContactPanel(
                SelectedChat.Messages,
                ShowOnlyPeerMessages,
                ContactMediaFilterIndex);

            foreach (var msg in items)
            {
                ContactMessages.Add(msg);
            }
        }

        OnPropertyChanged(nameof(HasContactMessages));
        OnPropertyChanged(nameof(ContactMessagesSummary));
    }
}
