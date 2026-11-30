using System.Diagnostics;
using SourceGit.ViewModels;

namespace SourceGit.Tests;

public sealed class GitRepositoryFixture : IDisposable
{
    private Repository? _repository;

    public GitRepositoryFixture()
    {
        Path = System.IO.Path.Combine(TestApplication.DataDirectory, "git-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
        try
        {
            RunGit("init", "--quiet");
            RunGit("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--allow-empty", "-m", "initial", "--quiet");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Path { get; }

    public Repository Open()
    {
        if (_repository != null)
            throw new InvalidOperationException("The fixture repository is already open.");

        _repository = new Repository(false, Path, System.IO.Path.Combine(Path, ".git"));
        _repository.Open();
        return _repository;
    }

    public void RunGit(params string[] args)
    {
        var start = new ProcessStartInfo("git")
        {
            WorkingDirectory = Path,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Git.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(15000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Git fixture setup timed out.");
        }

        if (process.ExitCode != 0)
            throw new InvalidOperationException($"Git fixture setup failed: {stderr.GetAwaiter().GetResult()} {stdout.GetAwaiter().GetResult()}");
    }

    public void Dispose()
    {
        _repository?.Close();
        var fullPath = System.IO.Path.GetFullPath(Path);
        if (!string.Equals(System.IO.Path.GetDirectoryName(fullPath), System.IO.Path.GetFullPath(TestApplication.DataDirectory), StringComparison.Ordinal) ||
            !System.IO.Path.GetFileName(fullPath).StartsWith("git-fixture-", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing to clean a directory outside the fixture root.");

        if (!Directory.Exists(fullPath))
            return;

        if ((File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("Refusing to clean a fixture reparse point.");

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var file in Directory.EnumerateFiles(fullPath, "*", options))
                {
                    var attributes = File.GetAttributes(file);
                    if ((attributes & FileAttributes.ReadOnly) != 0)
                        File.SetAttributes(file, attributes & ~FileAttributes.ReadOnly);
                }

                Directory.Delete(fullPath, true);
                return;
            }
            catch (Exception ex) when (attempt < 20 && ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(50);
            }
        }
    }
}
