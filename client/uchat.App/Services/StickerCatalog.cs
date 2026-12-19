namespace uchat.App.Services;

public sealed record StickerItem(string Id, string Emoji, string Label);

public static class StickerCatalog
{
    public static IReadOnlyList<string> QuickReactions { get; } =
    [
        "❤️", "👍", "🔥", "😂", "😮", "😢", "👏", "🎉",
    ];

    public static IReadOnlyList<string> Emojis { get; } =
    [
        "😀", "😂", "🥰", "😎", "🤔", "🥳",
        "👍", "👎", "❤️", "🔥", "🎉", "🚀",
        "👏", "🙌", "🤝", "💯", "✨", "👀",
        "🙏", "💪", "😭", "😱", "🤯", "😴",
        "☕", "🍕", "🎶", "💻", "⚡", "🌟",
        "🫶", "🫡", "💎", "🏆", "🎈", "🐱",
    ];

    public static IReadOnlyList<StickerItem> Stickers { get; } =
    [
        new("cool_cat", "😎", "Cool!"),
        new("rocket_go", "🚀", "To the moon!"),
        new("love_heart", "💖", "Love it!"),
        new("party_pop", "🥳", "Party!"),
        new("coffee_break", "☕", "Coffee break"),
        new("fire_lit", "🔥", "On fire!"),
        new("thinking_hmm", "🤔", "Hmm..."),
        new("thumbs_ok", "👍", "Approved!"),
        new("sleepy_zzz", "😴", "Good night"),
        new("music_vibe", "🎧", "Vibing"),
        new("coder_mode", "💻", "Coding..."),
        new("clap_gg", "🏆", "GG!"),
    ];
}
