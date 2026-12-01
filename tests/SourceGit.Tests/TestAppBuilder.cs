using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Fonts;
using NUnit.Framework;
using SourceGit.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]
[assembly: AvaloniaTestIsolation(AvaloniaTestIsolationLevel.PerAssembly)]

namespace SourceGit.Tests
{
    public static class TestAppBuilder
    {
        public static string TemporaryDirectory { get; } =
            Path.Combine(Path.GetTempPath(), $"SourceGit.Tests-{Guid.NewGuid():N}");

        public static AppBuilder BuildAvaloniaApp()
        {
            // Set the app's directories directly: calling SetupBasicDirectories could
            // migrate or read the developer's existing SourceGit configuration.
            Native.OS.BasicDirectories.ConfigDir = Path.Combine(TemporaryDirectory, "config");
            Native.OS.BasicDirectories.CacheDir = Path.Combine(TemporaryDirectory, "cache");
            Directory.CreateDirectory(Native.OS.BasicDirectories.ConfigDir);
            Directory.CreateDirectory(Native.OS.BasicDirectories.CacheDir);

            // Load the real application, including compiled XAML, styles, fonts and
            // localization. Do not start its desktop lifetime or launcher services.
            return AppBuilder.Configure<App>()
                .WithInterFont()
                .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
                .ConfigureFonts(manager => manager.AddFontCollection(new EmbeddedFontCollection(
                    new Uri("fonts:SourceGit"),
                    new Uri("avares://SourceGit/Resources/Fonts"))))
                .UseSkia()
                .UseHarfBuzz()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions
                {
                    UseHeadlessDrawing = false,
                    OverlayPopups = false,
                });
        }
    }

    [SetUpFixture]
    public class TestEnvironment
    {
        [OneTimeTearDown]
        public void RemoveTemporaryFiles()
        {
            if (Directory.Exists(TestAppBuilder.TemporaryDirectory))
                Directory.Delete(TestAppBuilder.TemporaryDirectory, true);
        }
    }
}
