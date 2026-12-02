using System.Reflection;

using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Integration")]
    public class LauncherSubrepositoryTests
    {
        [AvaloniaFact]
        public async Task Launcher_OpenSubrepositoryAfterWelcomeTab_PreservesRepositoryOrder()
        {
            using var state = new TestPreferencesScope();
            using var parent = new GitRepository();
            using var child = new GitRepository();
            await parent.CommitAsync("Parent");
            await child.CommitAsync("Child");
            var launcher = new ViewModels.Launcher(string.Empty);
            try
            {
                launcher.OpenRepositoryInTab(parent.Path, null!);
                var owner = Assert.Single(launcher.Pages);
                launcher.AddNewTab();
                var welcome = launcher.ActivePage;
                launcher.MoveTab(welcome, owner);
                Assert.Same(welcome, launcher.Pages[0]);
                Assert.Equal(new[] { parent.Path }, launcher.ActiveWorkspace.Repositories);

                launcher.OpenSubRepository(owner, child.Path);

                Assert.Equal(3, launcher.Pages.Count);
                Assert.Same(welcome, launcher.Pages[0]);
                Assert.Same(owner, launcher.Pages[1]);
                Assert.Equal(child.Path, Assert.IsType<ViewModels.Repository>(launcher.Pages[2].Data).FullPath);
                Assert.Same(launcher.Pages[2], launcher.ActivePage);
                Assert.Equal(new[] { parent.Path, child.Path }, launcher.ActiveWorkspace.Repositories);
                Assert.Equal(1, launcher.ActiveWorkspace.ActiveIdx);

                launcher.OpenSubRepository(owner, child.Path);
                Assert.Equal(3, launcher.Pages.Count);
                Assert.Equal(new[] { parent.Path, child.Path }, launcher.ActiveWorkspace.Repositories);
            }
            finally
            {
                launcher.CloseAll();
                // The application normally owns its launcher for the whole process.
                var handler = typeof(ViewModels.Launcher).GetMethod("DispatchNotification", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .CreateDelegate<Action<Models.Notification>>(launcher);
                Models.Notification.Raised -= handler;
            }
        }
    }
}
