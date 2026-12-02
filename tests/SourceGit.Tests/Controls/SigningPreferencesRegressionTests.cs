using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class SigningPreferencesRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task SigningFormatChange_ReplacesPreviousExecutableWithTheFormatsOwnSetting(bool hasX509Program)
        {
            using var environment = new GitTestEnvironment();
            var config = new Commands.Config(null);
            Assert.True(await config.SetAsync("gpg.program", "/fixture/openpgp"));
            if (hasX509Program)
                Assert.True(await config.SetAsync("gpg.x509.program", "/fixture/x509"));

            var window = new PreferencesWithoutSaving();
            try
            {
                window.Show();
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.Equal("/fixture/openpgp", window.GPGExecutableFile);

                window.GPGFormat = Models.GPGFormat.Supported.Single(format => format.Value == "x509");
                var timeout = Stopwatch.StartNew();
                while (window.GPGExecutableFile == "/fixture/openpgp" && timeout.Elapsed < TimeSpan.FromSeconds(5))
                    await Task.Delay(10);

                Assert.Equal(hasX509Program ? "/fixture/x509" : string.Empty, window.GPGExecutableFile);

                window.GPGFormat = Models.GPGFormat.Supported.Single(format => format.Value == "openpgp");
                timeout.Restart();
                while (window.GPGExecutableFile != "/fixture/openpgp" && timeout.Elapsed < TimeSpan.FromSeconds(5))
                    await Task.Delay(10);
                Assert.Equal("/fixture/openpgp", window.GPGExecutableFile);
            }
            finally
            {
                Dispatcher.UIThread.RunJobs();
                window.Close();
            }
        }

        private sealed class PreferencesWithoutSaving : Views.Preferences
        {
            protected override void OnClosing(WindowClosingEventArgs e)
            {
                // Observe format selection without persisting unrelated preference fields.
            }
        }
    }
}
