namespace uchat.App.Tests.TestSupport;

internal sealed class TempDirectoryScope : IDisposable
{
    public TempDirectoryScope()
    {
        DirectoryPath = Path.Combine(Path.GetTempPath(), $"uchat_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(DirectoryPath);
    }

    public string DirectoryPath { get; }

    public string FilePath(string fileName) => Path.Combine(DirectoryPath, fileName);

    public void Dispose()
    {
        if (Directory.Exists(DirectoryPath))
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
