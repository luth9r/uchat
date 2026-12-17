using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace uchat.App.ViewModels;

public sealed record ReactionBadgeViewModel(string Emoji, int Count, bool ReactedByCurrentUser)
{
    private static readonly IBrush ActiveBg = new ImmutableSolidColorBrush(Color.Parse("#3560CDFF"));
    private static readonly IBrush InactiveBg = new ImmutableSolidColorBrush(Color.Parse("#1FFFFFFF"));
    private static readonly IBrush ActiveBorder = new ImmutableSolidColorBrush(Color.Parse("#8060CDFF"));
    private static readonly IBrush InactiveBorder = new ImmutableSolidColorBrush(Color.Parse("#22FFFFFF"));

    public string DisplayText => $"{Emoji} {Count}";
    public IBrush BadgeBackground => ReactedByCurrentUser ? ActiveBg : InactiveBg;
    public IBrush BadgeBorderBrush => ReactedByCurrentUser ? ActiveBorder : InactiveBorder;
}
