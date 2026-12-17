using CommunityToolkit.Mvvm.ComponentModel;
using FluentAvalonia.UI.Controls;

namespace uchat.App.ViewModels;

public sealed partial class StatusBannerViewModel : ObservableObject
{
    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private InfoBarSeverity _severity = InfoBarSeverity.Warning;

    public bool HasMessage => !string.IsNullOrWhiteSpace(Message);

    partial void OnMessageChanged(string? value) => OnPropertyChanged(nameof(HasMessage));

    public void Show(string? message, InfoBarSeverity severity = InfoBarSeverity.Error)
    {
        Severity = severity;
        Message = message;
    }

    public void Dismiss() => Message = null;

    public void ClearIfMatches(string expectedMessage)
    {
        if (Message == expectedMessage)
        {
            Message = null;
        }
    }

    public async Task AutoDismissAfterAsync(string expectedMessage, TimeSpan delay)
    {
        await Task.Delay(delay);
        ClearIfMatches(expectedMessage);
    }
}
