using Avalonia;
using Avalonia.Headless;
using Avalonia.Media.Fonts;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(SourceGit.Tests.TestApplication))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace SourceGit.Tests;

public static class TestApplication
{
    private static readonly string RootDirectory = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "sourcegit-headless-tests"));
    public static string DataDirectory { get; } = Path.Combine(RootDirectory, Guid.NewGuid().ToString("N"));

    static TestApplication()
    {
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                var path = Path.GetFullPath(DataDirectory);
                if (Path.GetDirectoryName(path) == RootDirectory && Directory.Exists(path) &&
                    (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                    Directory.Delete(path, true);
            }
            catch (IOException)
            {
                // A background Git process may still be releasing files at shutdown.
            }
            catch (UnauthorizedAccessException)
            {
                // The OS may retain temporary files that cannot yet be removed.
            }
        };
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        Directory.CreateDirectory(DataDirectory);
        Native.OS.BasicDirectories.ConfigDir = DataDirectory;
        Native.OS.BasicDirectories.CacheDir = DataDirectory;
        Environment.SetEnvironmentVariable("GIT_CONFIG_GLOBAL", Path.Combine(DataDirectory, "gitconfig"));
        Environment.SetEnvironmentVariable("GIT_CONFIG_NOSYSTEM", "1");
        Environment.SetEnvironmentVariable("GIT_TERMINAL_PROMPT", "0");
        foreach (var name in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_INDEX_FILE", "GIT_COMMON_DIR", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_CONFIG_COUNT", "GIT_CONFIG_PARAMETERS", "GIT_AUTHOR_NAME", "GIT_AUTHOR_EMAIL", "GIT_COMMITTER_NAME", "GIT_COMMITTER_EMAIL" })
            Environment.SetEnvironmentVariable(name, null);

        return AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .ConfigureFonts(manager => manager.AddFontCollection(new EmbeddedFontCollection(
                new Uri("fonts:SourceGit", UriKind.Absolute),
                new Uri("avares://SourceGit/Resources/Fonts", UriKind.Absolute))))
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
