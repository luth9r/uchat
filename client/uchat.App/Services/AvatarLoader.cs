using Avalonia.Media.Imaging;

namespace uchat.App.Services;

internal static class AvatarLoader
{
    public static Bitmap? LoadFromFile(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath) || !File.Exists(avatarPath))
        {
            return null;
        }

        try
        {
            using var fs = File.OpenRead(avatarPath);
            using var ms = new MemoryStream();
            fs.CopyTo(ms);
            ms.Position = 0;
            return new Bitmap(ms);
        }
        catch (Exception)
        {
            return null;
        }
    }
}
