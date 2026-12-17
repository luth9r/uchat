namespace uchat.App.ViewModels;

public sealed record PendingAttachment(string FileName, string ContentType, byte[] Data)
{
    public string SizeText => FormatByteSize(Data.LongLength);

    public static string FormatByteSize(long bytes)
    {
        if (bytes < 1024)
        {
            return $"{bytes} B";
        }

        if (bytes < 1024 * 1024)
        {
            return $"{bytes / 1024.0:F1} KB";
        }

        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }
}
