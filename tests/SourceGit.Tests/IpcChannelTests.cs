using Avalonia.Headless.XUnit;
using SourceGit.Models;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Headless")]
public class IpcChannelTests
{
    [AvaloniaFact]
    public void SecondInstance_DeliversRequestAndWaitsForHandler()
    {
        using var runtime = new IsolatedRuntimeDirectory();
        using var first = new IpcChannel();
        Assert.True(first.IsFirstInstance);
        string? received = null;
        first.MessageReceived += message => received = message;
        first.StartListening();

        using var second = new IpcChannel();
        Assert.False(second.IsFirstInstance);
        second.SendToFirstInstance("example repository");

        Assert.Equal("example repository", received);
    }

    [AvaloniaFact]
    public void SecondInstance_ReportsFailureWhenHandlerCannotAcceptRequest()
    {
        using var runtime = new IsolatedRuntimeDirectory();
        using var first = new IpcChannel();
        first.MessageReceived += _ => throw new InvalidOperationException("Request failed");
        first.StartListening();

        using var second = new IpcChannel();
        Assert.False(second.IsFirstInstance);
        var error = Assert.Throws<IOException>(() => second.SendToFirstInstance("example repository"));
        Assert.IsType<AggregateException>(error.InnerException);
    }

    [AvaloniaFact]
    public void LockedFileWithoutListener_ReportsLockAndConnectionFailures()
    {
        using var runtime = new IsolatedRuntimeDirectory();
        using var heldLock = new FileStream(runtime.LockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var channel = new IpcChannel();

        Assert.False(channel.IsFirstInstance);
        var error = Assert.Throws<IOException>(() => channel.SendToFirstInstance(string.Empty));
        Assert.Contains(runtime.LockPath, error.Message);
        var causes = Assert.IsType<AggregateException>(error.InnerException);
        Assert.Equal(2, causes.InnerExceptions.Count);
    }

    [AvaloniaFact]
    public void LockPathThatIsADirectory_DoesNotSilentlyExit()
    {
        using var runtime = new IsolatedRuntimeDirectory();
        Directory.CreateDirectory(runtime.LockPath);

        try
        {
            var error = Record.Exception(() =>
            {
                using var channel = new IpcChannel();
                if (!channel.IsFirstInstance)
                    channel.SendToFirstInstance(string.Empty);
            });
            Assert.NotNull(error);
            Assert.True(error is IOException or UnauthorizedAccessException);
            Assert.Contains(runtime.LockPath, error.Message);
        }
        finally
        {
            Directory.Delete(runtime.LockPath);
        }
    }

    private sealed class IsolatedRuntimeDirectory : IDisposable
    {
        private readonly string? _previousRuntimeDirectory;

        public IsolatedRuntimeDirectory()
        {
            _previousRuntimeDirectory = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (OperatingSystem.IsLinux())
                Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", Native.OS.BasicDirectories.CacheDir);
            LockPath = Path.Combine(Native.OS.BasicDirectories.CacheDir, OperatingSystem.IsLinux() ? "sourcegit.instance.lock" : "process.lock");
            if (File.Exists(LockPath))
                File.Delete(LockPath);
        }

        public string LockPath { get; }

        public void Dispose()
        {
            if (File.Exists(LockPath))
                File.Delete(LockPath);
            Environment.SetEnvironmentVariable("XDG_RUNTIME_DIR", _previousRuntimeDirectory);
        }
    }
}
