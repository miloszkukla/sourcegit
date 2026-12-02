using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

using SourceGit.AI;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class AISharedKeyRegressionTests
    {
        [AvaloniaFact]
        public async Task EditApiKey_RotationInvalidatesEveryServiceSharingTheEndpoint()
        {
            var endpoint = $"https://shared-{Guid.NewGuid():N}.example.invalid/v1/";
            var preferences = ViewModels.Preferences.Instance;
            var previousServices = preferences.OpenAIServices;
            var first = new Service { Server = endpoint, Name = "First model", CachedApiKey = "fixture-old-key" };
            var second = new Service { Server = endpoint, Name = "Second model", CachedApiKey = "fixture-old-key" };
            var other = new Service { Server = "https://other.example.invalid/v1/", CachedApiKey = "fixture-other-key" };
            preferences.OpenAIServices = [first, other, second];
            ApiKeyManager.AddOrUpdate(new ApiKey { Service = endpoint, Storage = ApiKeyStorage.PlainText, KeyToAccess = "fixture-old-key" });
            var window = new PreferencesWithoutSaving { SelectedOpenAIService = second };
            Views.EditApiKey? dialog = null;
            try
            {
                window.Show();
                var tabs = window.GetVisualDescendants().OfType<TabControl>().Single();
                tabs.SelectedIndex = 6;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                var edit = window.GetVisualDescendants().OfType<Button>()
                    .Single(button => ReferenceEquals(button.DataContext, second) && button.Classes.Contains("flat"));

                edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                dialog = Assert.Single(window.OwnedWindows.OfType<Views.EditApiKey>());
                Assert.IsType<ApiKey>(dialog.DataContext).KeyToAccess = "fixture-rotated-key";
                dialog.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                dialog.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                var timeout = Stopwatch.StartNew();
                while (ApiKeyManager.Get(endpoint).KeyToAccess != "fixture-rotated-key" && timeout.Elapsed < TimeSpan.FromSeconds(5))
                    await Task.Delay(10);

                Assert.Multiple(
                    () => Assert.Equal("fixture-rotated-key", ApiKeyManager.Get(endpoint).GetRawApiKey()),
                    () => Assert.Empty(first.CachedApiKey),
                    () => Assert.Empty(second.CachedApiKey),
                    () => Assert.Equal("fixture-other-key", other.CachedApiKey));

                first.GetOpenAIClient();
                second.GetOpenAIClient();
                Assert.Equal("fixture-rotated-key", first.CachedApiKey);
                Assert.Equal("fixture-rotated-key", second.CachedApiKey);
            }
            finally
            {
                Dispatcher.UIThread.RunJobs();
                dialog?.Close();
                window.Close();
                preferences.OpenAIServices = previousServices;
                ApiKeyManager.Remove(endpoint);
            }
        }

        private sealed class PreferencesWithoutSaving : Views.Preferences
        {
            protected override void OnClosing(WindowClosingEventArgs e)
            {
                // This fixture exercises the edit-key dialog, not global Git configuration persistence.
            }
        }
    }
}
