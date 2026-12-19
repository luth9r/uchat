using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;

namespace uchat.App.Services;

internal static class UiPlatformHelper
{
    public static async void RunSafe(Func<Task> action, Action<string>? reportError = null)
    {
        try
        {
            await action();
        }
        catch (OperationCanceledException)
        {
            // User cancelled dialog or operation.
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"UI action failed: {ex}");
            reportError?.Invoke(ex.Message);
        }
    }

    public static async Task CopyTextAsync(Visual source, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (TopLevel.GetTopLevel(source)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public static async Task SaveBytesAsync(
        Visual source,
        string title,
        string suggestedFileName,
        byte[] bytes)
    {
        if (TopLevel.GetTopLevel(source)?.StorageProvider is not { } storage)
        {
            return;
        }

        var target = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
        });

        if (target is null)
        {
            return;
        }

        await using var stream = await target.OpenWriteAsync();
        await stream.WriteAsync(bytes);
    }

    public static async Task<IReadOnlyList<IStorageFile>> PickFilesAsync(
        Visual source,
        string title,
        bool allowMultiple,
        IReadOnlyList<FilePickerFileType>? fileTypeFilter = null)
    {
        if (TopLevel.GetTopLevel(source)?.StorageProvider is not { } storage)
        {
            return [];
        }

        return await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = allowMultiple,
            FileTypeFilter = fileTypeFilter,
        });
    }

    public static async Task<IReadOnlyList<IStorageFile>> TryGetClipboardFilesAsync(Visual source)
    {
        if (TopLevel.GetTopLevel(source)?.Clipboard is not { } clipboard)
        {
            return [];
        }

        var files = await clipboard.TryGetFilesAsync();
        return files is null ? [] : files.OfType<IStorageFile>().ToList();
    }

    public static async Task<byte[]?> TryGetClipboardPngBytesAsync(Visual source)
    {
        if (TopLevel.GetTopLevel(source)?.Clipboard is not { } clipboard)
        {
            return null;
        }

        using var bitmap = await clipboard.TryGetBitmapAsync();
        if (bitmap is null)
        {
            return null;
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms);
        return ms.ToArray();
    }
}
