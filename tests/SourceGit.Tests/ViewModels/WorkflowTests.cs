using Avalonia.Headless.NUnit;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class WorkflowTests
    {
        [Test]
        public void ConventionalCommit_RejectsMissingFieldsAndRecoversWithoutApplying()
        {
            var applied = new List<string>();
            var builder = new ViewModels.ConventionalCommitMessageBuilder(string.Empty, applied.Add);

            Assert.That(builder.Apply(), Is.False);
            Assert.That(builder.GetErrors(nameof(builder.Description)), Is.Not.Empty);
            Assert.That(applied, Is.Empty);
            builder.Description = "summary";
            builder.SelectedType = null;
            Assert.That(builder.Apply(), Is.False);
            Assert.That(builder.GetErrors(nameof(builder.SelectedType)), Is.Not.Empty);
            Assert.That(applied, Is.Empty);

            builder.SelectedType = builder.Types.Single(x => x.Type == "feat");
            Assert.That(builder.Apply(), Is.True);
            Assert.That(builder.HasErrors, Is.False);
            Assert.That(applied, Is.EqualTo(new[] { $"feat: summary{Environment.NewLine}{Environment.NewLine}" }));
        }

        [Test]
        public void ConventionalCommit_ComposesScopeDetailsBreakingChangeAndClosedIssue()
        {
            string? applied = null;
            var builder = new ViewModels.ConventionalCommitMessageBuilder(string.Empty, message => applied = message)
            {
                Scope = "api",
                Description = "replace the old endpoint",
                Detail = "Clients can migrate using the new route.",
                BreakingChanges = "the legacy route was removed",
                ClosedIssue = "#42",
            };
            builder.SelectedType = builder.Types.Single(x => x.Type == "fix");

            Assert.That(builder.Apply(), Is.True);

            var nl = Environment.NewLine;
            Assert.That(applied, Is.EqualTo($"fix(api)!: replace the old endpoint{nl}{nl}Clients can migrate using the new route.{nl}{nl}BREAKING CHANGE: the legacy route was removed{nl}{nl}Closed #42"));
        }

        [Test]
        public void ConventionalCommit_SelectedTypePrefillsOnlyWhenConfigured()
        {
            var builder = new ViewModels.ConventionalCommitMessageBuilder(string.Empty, _ => { }) { Description = "written by user" };

            builder.SelectedType = new Models.ConventionalCommitType("Documentation", "docs", "") { PrefillShortDesc = "document the API" };
            Assert.That(builder.Description, Is.EqualTo("document the API"));
            builder.Description = "custom summary";
            builder.SelectedType = new Models.ConventionalCommitType("Tests", "test", "");
            Assert.That(builder.Description, Is.EqualTo("custom summary"));
        }

        [Test]
        public void AddRemote_ValidatesDuplicateNameUrlAndSSHKeyConditionally()
        {
            using var directory = new TestDirectory();
            var repo = CreateRepository(directory);
            repo.Remotes.Add(new Models.Remote { Name = "origin", URL = "https://example.test/repo.git" });
            var form = new ViewModels.AddRemote(repo) { Name = "origin", Url = "https://example.test/other.git" };

            Assert.That(form.Check(), Is.False);
            Assert.That(form.GetErrors(nameof(form.Name)), Is.Not.Empty);
            form.Name = "backup";
            form.Url = "https://example.test/repo.git";
            Assert.That(form.Check(), Is.False);
            Assert.That(form.GetErrors(nameof(form.Url)), Is.Not.Empty);
            form.Url = "https://example.test/backup.git";
            form.SSHKey = System.IO.Path.Combine(directory.Path, "missing-key");
            Assert.That(form.UseSSH, Is.False);
            Assert.That(form.Check(), Is.True);

            form.Url = "git@example.test:org/backup.git";
            Assert.That(form.UseSSH, Is.True);
            Assert.That(form.Check(), Is.False);
            Assert.That(form.GetErrors(nameof(form.SSHKey)), Is.Not.Empty);
            form.SSHKey = string.Empty;
            Assert.That(form.Check(), Is.True);
            form.SSHKey = directory.WriteFile("test-key", "test fixture key contents");
            Assert.That(form.Check(), Is.True);
            form.SSHKey = System.IO.Path.Combine(directory.Path, "missing-key");
            Assert.That(form.HasErrors, Is.True);
            form.Url = "https://example.test/backup.git";
            Assert.That(form.Check(), Is.True);
            Assert.That(form.GetErrors(nameof(form.SSHKey)), Is.Empty);
        }

        [Test]
        public async Task SetPushUrl_EmptyInputCanRemoveOverrideAndUnchangedInputCompletesLocally()
        {
            var remote = new Models.Remote { Name = "origin", URL = "https://example.test/fetch.git", PushURL = "https://example.test/push.git" };
            var form = new ViewModels.SetPushURL(null, remote);

            Assert.That(form.PushURL, Is.EqualTo("https://example.test/push.git"));
            Assert.That(await form.Sure(), Is.True, "An unchanged URL must return before accessing a repository or Git.");
            Assert.That(remote.PushURL, Is.EqualTo("https://example.test/push.git"));
            form.PushURL = "not a remote URL";
            Assert.That(form.Check(), Is.False);
            form.PushURL = string.Empty;
            Assert.That(form.Check(), Is.True);
            Assert.That(form.HasErrors, Is.False);
            var fallback = new ViewModels.SetPushURL(null, new Models.Remote { Name = "origin", URL = "https://example.test/fetch.git", PushURL = string.Empty });
            Assert.That(fallback.PushURL, Is.EqualTo("https://example.test/fetch.git"));
        }

        [AvaloniaTest]
        public void CustomActionPalette_FiltersScopeSortsGlobalsFirstAndKeepsVisibleSelection()
        {
            using var state = new TestPreferencesScope();
            using var directory = new TestDirectory();
            var palette = CreateActionPalette(state, directory);
            Assert.That(palette.VisibleActions.Select(x => (x.Name, x.IsGlobal)), Is.EqualTo(new[]
            {
                ("global alpha", true), ("Global beta", true), ("local alpha", false), ("Local beta", false),
            }));
            var local = palette.VisibleActions[2];
            palette.Selected = local;

            palette.Filter = "  ALPHA  ";

            Assert.That(palette.VisibleActions.Select(x => x.Name), Is.EqualTo(new[] { "global alpha", "local alpha" }));
            Assert.That(palette.Selected, Is.SameAs(local));
            palette.Filter = "global";
            Assert.That(palette.VisibleActions.Select(x => x.Name), Is.EqualTo(new[] { "global alpha", "Global beta" }));
            Assert.That(palette.Selected.Name, Is.EqualTo("global alpha"));
        }

        [AvaloniaTest]
        public void CustomActionPalette_NoMatchesClearSelectionAndClearFilterRestoresOptions()
        {
            using var state = new TestPreferencesScope();
            using var directory = new TestDirectory();
            var palette = CreateActionPalette(state, directory);

            palette.Filter = "no action matches this";
            Assert.That(palette.VisibleActions, Is.Empty);
            Assert.That(palette.Selected, Is.Null);
            palette.ClearFilter();
            Assert.That(palette.Filter, Is.Empty);
            Assert.That(palette.VisibleActions.Select(x => x.Name), Is.EqualTo(new[] { "global alpha", "Global beta", "local alpha", "Local beta" }));
        }

        [Test]
        public void LauncherPage_DirtyFlagsCanBeAddedAndRemovedIndependently()
        {
            var page = new ViewModels.LauncherPage(new ViewModels.RepositoryNode(), null);
            page.ChangeDirtyState(Models.DirtyState.HasLocalChanges, false);
            page.ChangeDirtyState(Models.DirtyState.HasPendingPullOrPush, false);
            page.ChangeDirtyState(Models.DirtyState.HasLocalChanges, false);
            Assert.That(page.DirtyState, Is.EqualTo(Models.DirtyState.HasLocalChanges | Models.DirtyState.HasPendingPullOrPush));
            page.ChangeDirtyState(Models.DirtyState.HasLocalChanges, true);
            page.ChangeDirtyState(Models.DirtyState.HasLocalChanges, true);
            Assert.That(page.DirtyState, Is.EqualTo(Models.DirtyState.HasPendingPullOrPush));
            page.ChangeDirtyState(Models.DirtyState.HasPendingPullOrPush, true);
            Assert.That(page.DirtyState, Is.EqualTo(Models.DirtyState.None));
        }

        [Test]
        public void LauncherPage_CancelPreservesRunningPopupButClearsIdlePopup()
        {
            var popup = new ViewModels.Popup { InProgress = true };
            var page = new ViewModels.LauncherPage(new ViewModels.RepositoryNode(), null) { Popup = popup };

            page.CancelPopup();
            Assert.That(page.Popup, Is.SameAs(popup));
            Assert.That(page.CanCreatePopup(), Is.False);
            popup.InProgress = false;
            page.CancelPopup();
            Assert.That(page.Popup, Is.Null);
            Assert.That(page.CanCreatePopup(), Is.True);
        }

        [Test]
        public async Task LauncherPage_ProcessInvalidPopupDoesNotBeginWork()
        {
            var popup = new ViewModels.CreateGroup(null);
            var page = new ViewModels.LauncherPage(new ViewModels.RepositoryNode(), null) { Popup = popup };

            await page.ProcessPopupAsync();

            Assert.That(page.Popup, Is.SameAs(popup));
            Assert.That(popup.InProgress, Is.False);
            Assert.That(popup.HasErrors, Is.True);
            Assert.That(popup.GetErrors(nameof(popup.Name)), Is.Not.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task LauncherPage_PopupCompletionClearsOnlySuccessfulWorkAndPreventsReentry(bool succeeds)
        {
            var popup = new ControlledPopup();
            var page = new ViewModels.LauncherPage(new ViewModels.RepositoryNode(), null) { Popup = popup };

            var running = page.ProcessPopupAsync();
            Assert.That(popup.InProgress, Is.True);
            Assert.That(page.CanCreatePopup(), Is.False);
            await page.ProcessPopupAsync();
            page.CancelPopup();
            Assert.That(page.Popup, Is.SameAs(popup));
            Assert.That(popup.Starts, Is.EqualTo(1));
            popup.Completion.SetResult(succeeds);
            await running;

            Assert.That(popup.InProgress, Is.False);
            Assert.That(page.CanCreatePopup(), Is.True);
            Assert.That(page.Popup, succeeds ? Is.Null : Is.SameAs(popup));
        }

        private static ViewModels.Repository CreateRepository(TestDirectory directory) =>
            new(false, directory.Path, directory.CreateDirectory(".git"));

        private static ViewModels.ExecuteCustomActionCommandPalette CreateActionPalette(TestPreferencesScope state, TestDirectory directory)
        {
            state.Preferences.CustomActions =
            [
                new Models.CustomAction { Name = "Global beta", Scope = Models.CustomActionScope.Repository },
                new Models.CustomAction { Name = "ignored global", Scope = Models.CustomActionScope.Commit },
                new Models.CustomAction { Name = "global alpha", Scope = Models.CustomActionScope.Repository },
            ];
            directory.WriteFile(".git/sourcegit.settings", """
                {"CustomActions":[{"Name":"Local beta","Scope":0},{"Name":"ignored local","Scope":1},{"Name":"local alpha","Scope":0}]}
                """);
            return new ViewModels.ExecuteCustomActionCommandPalette(CreateRepository(directory));
        }

        internal sealed class ControlledPopup : ViewModels.Popup
        {
            public TaskCompletionSource<bool> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public int Starts { get; private set; }

            public override Task<bool> Sure()
            {
                Starts++;
                return Completion.Task;
            }
        }
    }
}
