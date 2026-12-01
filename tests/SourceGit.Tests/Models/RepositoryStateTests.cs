using System.Text.Json;

using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RepositoryStateTests
    {
        [Test]
        public void UpdateHistoryFilters_AddDuplicateSwitchModeAndRemove_PreservesModeInvariant()
        {
            var state = new RepositoryUIStates();
            Assert.That(state.GetHistoryFilterMode(), Is.EqualTo(FilterMode.None));

            Assert.That(state.UpdateHistoryFilters("refs/heads/main", FilterType.LocalBranch, FilterMode.Included), Is.True);
            Assert.That(state.UpdateHistoryFilters("refs/heads/main", FilterType.LocalBranch, FilterMode.Included), Is.False);
            Assert.That(state.UpdateHistoryFilters("v1", FilterType.Tag, FilterMode.Included), Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(Filters(state), Is.EqualTo(new[]
                {
                    ("refs/heads/main", FilterType.LocalBranch, FilterMode.Included),
                    ("v1", FilterType.Tag, FilterMode.Included),
                }));
                Assert.That(state.GetHistoryFilterMode("v1"), Is.EqualTo(FilterMode.Included));
                Assert.That(state.GetHistoryFiltersMap(), Is.EquivalentTo(new Dictionary<string, FilterMode>
                {
                    ["refs/heads/main"] = FilterMode.Included,
                    ["v1"] = FilterMode.Included,
                }));
            });

            Assert.That(state.UpdateHistoryFilters("refs/remotes/origin/old", FilterType.RemoteBranch, FilterMode.Excluded), Is.True);
            Assert.That(Filters(state), Is.EqualTo(new[] { ("refs/remotes/origin/old", FilterType.RemoteBranch, FilterMode.Excluded) }));
            Assert.That(state.GetHistoryFilterMode(), Is.EqualTo(FilterMode.Excluded));

            Assert.That(state.UpdateHistoryFilters("refs/remotes/origin/old", FilterType.LocalBranch, FilterMode.None), Is.False);
            Assert.That(state.UpdateHistoryFilters("refs/remotes/origin/old", FilterType.RemoteBranch, FilterMode.None), Is.True);
            Assert.That(state.UpdateHistoryFilters("missing", FilterType.Tag, FilterMode.None), Is.False);
            Assert.Multiple(() =>
            {
                Assert.That(state.HistoryFilters, Is.Empty);
                Assert.That(state.GetHistoryFilterMode(), Is.EqualTo(FilterMode.None));
                Assert.That(state.GetHistoryFilterMode("missing"), Is.EqualTo(FilterMode.None));
            });
        }

        [Test]
        public void HistoryFilters_FolderCoverageAndRemoval_RespectTypeAndPathBoundaries()
        {
            var state = new RepositoryUIStates
            {
                HistoryFilters =
                [
                    new("refs/heads/feature", FilterType.LocalBranchFolder, FilterMode.Included),
                    new("refs/heads/feature/a", FilterType.LocalBranch, FilterMode.Included),
                    new("refs/heads/features/a", FilterType.LocalBranch, FilterMode.Included),
                    new("refs/heads/feature/tag", FilterType.Tag, FilterMode.Included),
                ],
            };

            Assert.Multiple(() =>
            {
                Assert.That(state.IsCoveredByFolderFilter("refs/heads/feature/a", FilterType.LocalBranchFolder), Is.True);
                Assert.That(state.IsCoveredByFolderFilter("refs/heads/features/a", FilterType.LocalBranchFolder), Is.False);
                Assert.That(state.IsCoveredByFolderFilter("refs/heads/feature", FilterType.LocalBranchFolder), Is.False);
                Assert.That(state.IsCoveredByFolderFilter("refs/heads/feature/a", FilterType.RemoteBranchFolder), Is.False);
            });

            state.RemoveBranchFiltersByPrefix("refs/heads/feature");
            Assert.That(Filters(state), Is.EqualTo(new[]
            {
                ("refs/heads/feature", FilterType.LocalBranchFolder, FilterMode.Included),
                ("refs/heads/features/a", FilterType.LocalBranch, FilterMode.Included),
                ("refs/heads/feature/tag", FilterType.Tag, FilterMode.Included),
            }));

            state.RemoveHistoryFilter("refs/heads/feature", FilterType.LocalBranch);
            Assert.That(state.HistoryFilters.Count, Is.EqualTo(3));
            state.RemoveHistoryFilter("refs/heads/feature", FilterType.LocalBranchFolder);
            Assert.That(Filters(state), Is.EqualTo(new[]
            {
                ("refs/heads/features/a", FilterType.LocalBranch, FilterMode.Included),
                ("refs/heads/feature/tag", FilterType.Tag, FilterMode.Included),
            }));
        }

        [Test]
        public void RenameBranchFilter_IdenticalNamesAcrossTypes_RenamesOnlyLocalBranch()
        {
            var state = new RepositoryUIStates
            {
                HistoryFilters =
                [
                    new("refs/heads/old", FilterType.Tag, FilterMode.Included),
                    new("refs/heads/old", FilterType.RemoteBranch, FilterMode.Included),
                    new("refs/heads/old", FilterType.LocalBranch, FilterMode.Included),
                    new("refs/heads/older", FilterType.LocalBranch, FilterMode.Included),
                ],
            };

            state.RenameBranchFilter("refs/heads/old", "refs/heads/new");

            Assert.That(Filters(state), Is.EqualTo(new[]
            {
                ("refs/heads/old", FilterType.Tag, FilterMode.Included),
                ("refs/heads/old", FilterType.RemoteBranch, FilterMode.Included),
                ("refs/heads/new", FilterType.LocalBranch, FilterMode.Included),
                ("refs/heads/older", FilterType.LocalBranch, FilterMode.Included),
            }));
        }

        [Test]
        public void BuildHistoryParams_NormalAndFocusedModes_EmitFlagsAndReferenceScopes()
        {
            var state = new RepositoryUIStates();

            Assert.That(state.BuildHistoryParams_NormalMode(""), Is.EqualTo("--date-order --branches --remotes --tags HEAD"));
            Assert.That(state.BuildHistoryParams_FocusOnCurrentBranchMode(""), Is.EqualTo("--date-order HEAD "));

            state.EnableTopoOrderInHistory = true;
            state.HistoryShowFlags = HistoryShowFlags.Reflog | HistoryShowFlags.FirstParentOnly | HistoryShowFlags.SimplifyByDecoration;

            Assert.Multiple(() =>
            {
                Assert.That(state.BuildHistoryParams_NormalMode(""), Is.EqualTo("--topo-order --reflog --first-parent --simplify-by-decoration --branches --remotes --tags HEAD"));
                Assert.That(state.BuildHistoryParams_FocusOnCurrentBranchMode("refs/remotes/origin/main"), Is.EqualTo("--topo-order --first-parent --simplify-by-decoration HEAD refs/remotes/origin/main"));
            });
        }

        [Test]
        public void BuildHistoryParams_IncludedFilters_UsesEachReferenceKindInOrder()
        {
            var state = new RepositoryUIStates
            {
                HistoryFilters =
                [
                    new("refs/heads/main", FilterType.LocalBranch, FilterMode.Included),
                    new("refs/heads/feature", FilterType.LocalBranchFolder, FilterMode.Included),
                    new("refs/remotes/origin/main", FilterType.RemoteBranch, FilterMode.Included),
                    new("refs/remotes/origin/topic", FilterType.RemoteBranchFolder, FilterMode.Included),
                    new("v1", FilterType.Tag, FilterMode.Included),
                ],
            };

            Assert.That(state.BuildHistoryParams_NormalMode(""), Is.EqualTo("--date-order refs/heads/main --branches=feature/* refs/remotes/origin/main --remotes=origin/topic/* refs/tags/v1 "));
        }

        [TestCase(null, false, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_NoOperation")]
        [TestCase("MERGE_HEAD", false, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_Merge")]
        [TestCase("CHERRY_PICK_HEAD", false, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_CherryPick")]
        [TestCase("REVERT_HEAD", false, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_Revert")]
        [TestCase("rebase-merge", true, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_RebaseMerge")]
        [TestCase("rebase-apply", true, TestName = "BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead_RebaseApply")]
        public void BuildHistoryParams_ExcludedFilters_GroupScopesAndPreserveInProgressHead(string? marker, bool markerIsDirectory)
        {
            using var directory = new TestDirectory();
            if (marker != null)
            {
                if (markerIsDirectory)
                    directory.CreateDirectory(marker);
                else
                    directory.WriteFile(marker, "operation");
            }

            var state = new RepositoryUIStates
            {
                HistoryFilters =
                [
                    new("v1", FilterType.Tag, FilterMode.Excluded),
                    new("refs/remotes/origin/topic", FilterType.RemoteBranchFolder, FilterMode.Excluded),
                    new("refs/heads/main", FilterType.LocalBranch, FilterMode.Excluded),
                    new("refs/remotes/origin/main", FilterType.RemoteBranch, FilterMode.Excluded),
                    new("refs/heads/topic", FilterType.LocalBranchFolder, FilterMode.Excluded),
                ],
            };
            var expected = "--date-order --exclude=\"main\" --decorate-refs-exclude=\"refs/heads/main\" " +
                "--exclude=\"topic/*\" --decorate-refs-exclude=\"refs/heads/topic/*\" --branches " +
                (marker != null ? "HEAD " : "") +
                "--exclude=\"origin/topic/*\" --decorate-refs-exclude=\"refs/remotes/origin/topic/*\" " +
                "--exclude=\"origin/main\" --decorate-refs-exclude=\"refs/remotes/origin/main\" " +
                "--exclude=origin/HEAD --remotes --exclude=\"v1\" --decorate-refs-exclude=\"refs/tags/v1\" --tags ";

            Assert.That(state.BuildHistoryParams_NormalMode(directory.Path), Is.EqualTo(expected));
        }

        [Test]
        public void AddRecentCommitMessage_NormalizesPromotesAndBoundsHistory()
        {
            var state = new RepositoryUIStates();
            state.AddRecentCommitMessage("  subject\r\nbody  ");
            Assert.That(state.RecentCommitMessages, Is.EqualTo(new[] { "subject\nbody" }));

            for (var index = 1; index <= 8; index++)
                state.AddRecentCommitMessage($"message-{index}");
            Assert.That(state.RecentCommitMessages, Is.EqualTo(new[]
            {
                "message-8", "message-7", "message-6", "message-5", "message-4", "message-3", "message-2", "message-1", "subject\nbody",
            }));

            state.AddRecentCommitMessage("message-9");
            Assert.That(state.RecentCommitMessages, Is.EqualTo(new[]
            {
                "message-9", "message-8", "message-7", "message-6", "message-5", "message-4", "message-3", "message-2", "message-1", "subject\nbody",
            }));

            state.AddRecentCommitMessage("message-10");
            Assert.That(state.RecentCommitMessages, Is.EqualTo(new[]
            {
                "message-10", "message-9", "message-8", "message-7", "message-6", "message-5", "message-4", "message-3", "message-2", "message-1",
            }));

            state.AddRecentCommitMessage(" message-3 ");
            string[] promoted = ["message-3", "message-10", "message-9", "message-8", "message-7", "message-6", "message-5", "message-4", "message-2", "message-1"];
            Assert.That(state.RecentCommitMessages, Is.EqualTo(promoted));
            state.AddRecentCommitMessage("message-3");
            Assert.That(state.RecentCommitMessages, Is.EqualTo(promoted));
        }

        [Test]
        public void RepositoryUIStates_SaveThenLoad_RoundTripsUserChoicesAndHistory()
        {
            using var directory = new TestDirectory();
            var state = RepositoryUIStates.Load(directory.Path);
            state.HistoryShowFlags = HistoryShowFlags.Reflog | HistoryShowFlags.FirstParentOnly;
            state.AuthorColumnWidth = 173.5;
            state.PreferRebaseInsteadOfMerge = false;
            state.PinnedBranches = ["refs/heads/feature"];
            state.HistoryFilters.Add(new HistoryFilter("v1", FilterType.Tag, FilterMode.Excluded) { IsValid = false });
            state.LastCommitMessage = "summary\nbody";
            state.RecentCommitMessages = ["first", "second"];

            state.Save();
            var loaded = RepositoryUIStates.Load(directory.Path);
            var file = Path.Combine(directory.Path, "sourcegit.uistates");
            using var json = JsonDocument.Parse(File.ReadAllText(file));

            Assert.Multiple(() =>
            {
                Assert.That(loaded.HistoryShowFlags, Is.EqualTo(HistoryShowFlags.Reflog | HistoryShowFlags.FirstParentOnly));
                Assert.That(loaded.AuthorColumnWidth, Is.EqualTo(173.5));
                Assert.That(loaded.PreferRebaseInsteadOfMerge, Is.False);
                Assert.That(loaded.PinnedBranches, Is.EqualTo(new[] { "refs/heads/feature" }));
                Assert.That(Filters(loaded), Is.EqualTo(new[] { ("v1", FilterType.Tag, FilterMode.Excluded) }));
                Assert.That(loaded.HistoryFilters[0].IsValid, Is.True);
                Assert.That(loaded.LastCommitMessage, Is.EqualTo("summary\nbody"));
                Assert.That(loaded.RecentCommitMessages, Is.EqualTo(new[] { "first", "second" }));
                Assert.That(json.RootElement.GetProperty("HistoryFilters")[0].TryGetProperty("IsValid", out _), Is.False);
                Assert.That(json.RootElement.GetProperty("LastCommitMessage").GetString(), Is.EqualTo("summary\nbody"));
                Assert.That(File.Exists(file + ".tmp"), Is.False);
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void RepositoryUIStates_Load_MissingOrMalformedContent_UsesDefaults(bool corruptFile)
        {
            using var directory = new TestDirectory();
            if (corruptFile)
                directory.WriteFile("sourcegit.uistates", "{broken json");

            var state = RepositoryUIStates.Load(directory.Path);

            Assert.Multiple(() =>
            {
                Assert.That(state.PreferRebaseInsteadOfMerge, Is.True);
                Assert.That(state.HistoryShowFlags, Is.EqualTo(HistoryShowFlags.None));
                Assert.That(state.HistoryFilters, Is.Empty);
                Assert.That(state.RecentCommitMessages, Is.Empty);
            });
        }

        [Test]
        public void RepositorySettings_CustomActions_MoveAndRemovePreserveRelativeOrder()
        {
            var settings = new RepositorySettings();
            var first = settings.AddNewCustomAction();
            Assert.Multiple(() =>
            {
                Assert.That(first.Name, Is.EqualTo("Unnamed Action"));
                Assert.That(settings.CustomActions, Is.EqualTo(new[] { first }));
            });
            first.Name = "A";
            var second = settings.AddNewCustomAction();
            second.Name = "B";
            var third = settings.AddNewCustomAction();
            third.Name = "C";

            settings.MoveCustomActionUp(second);
            Assert.That(settings.CustomActions.Select(action => action.Name), Is.EqualTo(new[] { "B", "A", "C" }));
            settings.MoveCustomActionUp(second);
            Assert.That(settings.CustomActions.Select(action => action.Name), Is.EqualTo(new[] { "B", "A", "C" }));

            settings.MoveCustomActionDown(second);
            Assert.That(settings.CustomActions.Select(action => action.Name), Is.EqualTo(new[] { "A", "B", "C" }));
            settings.MoveCustomActionDown(third);
            settings.RemoveCustomAction(null!);
            Assert.That(settings.CustomActions.Select(action => action.Name), Is.EqualTo(new[] { "A", "B", "C" }));

            settings.RemoveCustomAction(second);
            Assert.That(settings.CustomActions.Select(action => action.Name), Is.EqualTo(new[] { "A", "C" }));
        }

        private static (string, FilterType, FilterMode)[] Filters(RepositoryUIStates state) =>
            state.HistoryFilters.Select(filter => (filter.Pattern, filter.Type, filter.Mode)).ToArray();
    }
}
