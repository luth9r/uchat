using Avalonia.Threading;

namespace uchat.App.Tests.TestSupport;

internal static class UiWaitHelper
{
    public static async Task WaitUntilAsync(
        Func<bool> condition,
        string description,
        TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        Dispatcher.UIThread.RunJobs();

        while (!condition())
        {
            if (DateTime.UtcNow >= deadline)
            {
                throw new TimeoutException($"Timed out waiting for: {description}");
            }

            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
        }
    }
}
