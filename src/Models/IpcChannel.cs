using System;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SourceGit.Models
{
    public class IpcChannel : IDisposable
    {
        public bool IsFirstInstance { get; private set; }

        public event Action<string> MessageReceived;

        public IpcChannel()
        {
            IsFirstInstance = false;

            var lockFile = GetLockFilePath();
            _lockFilePath = lockFile.Path;

            if (OperatingSystem.IsLinux() && lockFile.NeedChangePermissions)
            {
                // On Linux, if the lock file is created in the XDG_RUNTIME_DIR, we need to set the permissions to 700 (rwx------) to ensure that only the current user can access it.
                try
                {
                    _singletonLock = new FileStream(_lockFilePath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
                    File.SetUnixFileMode(_lockFilePath, File.GetUnixFileMode(_lockFilePath) | UnixFileMode.StickyBit);
                    IsFirstInstance = true;
                }
                catch (IOException) when (_singletonLock == null && File.Exists(_lockFilePath))
                {
                    try
                    {
                        _singletonLock = new FileStream(_lockFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                        IsFirstInstance = true;
                    }
                    catch (IOException ex)
                    {
                        _lockFailure = ex;
                    }
                }
                catch
                {
                    _singletonLock?.Dispose();
                    throw;
                }
            }
            else
            {
                try
                {
                    _singletonLock = File.Open(_lockFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    IsFirstInstance = true;
                }
                catch (IOException ex)
                {
                    _lockFailure = ex;
                }
            }

            if (IsFirstInstance)
            {
                try
                {
                    _server = new NamedPipeServerStream(
                        GetPipeName(),
                        PipeDirection.InOut,
                        -1,
                        PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    _cancellationTokenSource = new CancellationTokenSource();
                }
                catch
                {
                    _singletonLock?.Dispose();
                    throw;
                }
            }
        }

        public void StartListening()
        {
            _ = Task.Run(StartServer);
        }

        public void SendToFirstInstance(string cmd)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", GetPipeName(), PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
                {
                    client.Connect(5000);

                    using (var writer = new StreamWriter(client, Encoding.UTF8, 1024, leaveOpen: true))
                    {
                        writer.WriteLine(cmd);
                        writer.Flush();
                    }

                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    var response = new byte[1];
                    if (client.ReadAsync(response, timeout.Token).AsTask().GetAwaiter().GetResult() != 1 || response[0] != 1)
                        throw new IOException("The running instance did not acknowledge the request.");
                }
            }
            catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or UnauthorizedAccessException)
            {
                throw new IOException($"Could not acquire the application lock ({_lockFilePath}): {_lockFailure?.Message}\nCould not deliver the request to another instance: {ex.Message}", new AggregateException(_lockFailure, ex));
            }
        }

        public void Dispose()
        {
            _cancellationTokenSource?.Cancel();
            _server?.Dispose();
            _singletonLock?.Dispose();
        }

        private LockFile GetLockFilePath()
        {
            // On Windows and macOS, we can use the cache directory for the lock file.
            if (!OperatingSystem.IsLinux())
                return new LockFile(Path.Combine(Native.OS.BasicDirectories.CacheDir, "process.lock"), false);

            // On Linux, we should first check if the app is running in portable mode.
            var appImage = Environment.GetEnvironmentVariable("APPIMAGE");
            if (!string.IsNullOrEmpty(appImage) && File.Exists(appImage))
            {
                var portableDir = Path.Combine(Path.GetDirectoryName(appImage)!, "data");
                if (Directory.Exists(portableDir))
                    return new LockFile(Path.Combine(portableDir, "process.lock"), false);
            }

            // If not in portable mode, we should use the XDG_RUNTIME_DIR environment variable for the lock file.
            var runtimeDir = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
            if (string.IsNullOrEmpty(runtimeDir) || !Directory.Exists(runtimeDir))
                return new LockFile(Path.Combine(Native.OS.BasicDirectories.CacheDir, "process.lock"), false);

            return new LockFile(Path.Combine(runtimeDir, "sourcegit.instance.lock"), true);
        }

        private string GetPipeName()
        {
            // SourceGit does not support multiple instances on macOS, so we can use a fixed pipe name for macOS.
            if (OperatingSystem.IsMacOS())
                return "SourceGit";

            // Windows and Linux can have multiple instances of SourceGit running (portable-mode), so we need to generate a unique pipe name based on the data directory.
            var dataDir = Native.OS.BasicDirectories.CacheDir.Replace('\\', '/').TrimEnd('/');
            var hashStr = $"{Environment.UserName}_{dataDir}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashStr))).Substring(0, 10);
            return $"SG_{hash}";
        }

        private async Task StartServer()
        {
            while (!_cancellationTokenSource.IsCancellationRequested)
            {
                try
                {
                    await _server.WaitForConnectionAsync(_cancellationTokenSource.Token);

                    if (!_cancellationTokenSource.IsCancellationRequested)
                    {
                        using var reader = new StreamReader(_server, Encoding.UTF8, true, 1024, leaveOpen: true);
                        var line = await reader.ReadLineAsync(_cancellationTokenSource.Token);
                        if (line != null)
                        {
                            MessageReceived?.Invoke(line.Trim());
                            await _server.WriteAsync(new byte[] { 1 }, _cancellationTokenSource.Token);
                        }
                    }

                    _server.Disconnect();
                }
                catch
                {
                    if (!_cancellationTokenSource.IsCancellationRequested && _server.IsConnected)
                        _server.Disconnect();
                }
            }
        }

        private record LockFile(string Path, bool NeedChangePermissions);

        private string _lockFilePath = null;
        private IOException _lockFailure = null;
        private FileStream _singletonLock = null;
        private NamedPipeServerStream _server = null;
        private CancellationTokenSource _cancellationTokenSource = null;
    }
}
