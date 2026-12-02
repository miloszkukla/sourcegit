using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;

using SourceGit.AI;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class AIKeyStorageRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(ApiKeyStorage.PlainText)]
        [InlineData(ApiKeyStorage.EnvironmentVariable)]
        public void StorageChange_LeavingUnavailableKeychainReenablesDialog(ApiKeyStorage destination)
        {
            var keychainProperty = typeof(Native.OS).GetProperty(nameof(Native.OS.Keychain))!;
            var previousKeychain = Native.OS.Keychain;
            keychainProperty.SetValue(null, null);
            var key = new ApiKey();
            var dialog = new Views.EditApiKey(key);
            try
            {
                dialog.Show();
                dialog.UpdateLayout();
                var storage = dialog.GetVisualDescendants().OfType<ComboBox>().Single();
                var confirm = dialog.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"));
                var password = dialog.GetVisualDescendants().OfType<TextBox>().Single(box => box.PasswordChar == '*');

                storage.SelectedIndex = (int)ApiKeyStorage.SystemKeychain;
                Dispatcher.UIThread.RunJobs();
                Assert.Multiple(
                    () => Assert.False(confirm.IsEnabled),
                    () => Assert.False(password.IsEnabled));

                storage.SelectedIndex = (int)destination;
                Dispatcher.UIThread.RunJobs();

                Assert.Multiple(
                    () => Assert.Equal(destination, key.Storage),
                    () => Assert.True(confirm.IsEnabled),
                    () => Assert.True(password.IsEnabled));
            }
            finally
            {
                dialog.Close();
                keychainProperty.SetValue(null, previousKeychain);
            }
        }
    }
}
