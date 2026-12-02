using System.Reflection;

using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class RevisionTreeLoadRegressionTests
    {
        [AvaloniaFact]
        public async Task RevisionTree_AttachingDuringLoad_DoesNotDuplicateTheCurrentRequest()
        {
            using var directory = new TestDirectory();
            var model = CreateModel(directory);
            var tree = new Views.RevisionFileTreeView { DataContext = model };
            model.SelectRevision("current");
            tree.Revision = "current";
            var window = ControlTestHost.Create(tree);
            try
            {
                ControlTestHost.Show(window);
                Assert.Equal(new[] { "current" }, model.Requests);
                model.Complete("current", "current.txt");
                await DrainDispatcher();
                Assert.Equal(new[] { "current.txt" }, tree.Rows.Select(row => row.Backend.Path));
            }
            finally
            {
                model.Complete("current", "current.txt");
                await DrainDispatcher();
                window.Close();
            }
        }

        [AvaloniaTheory]
        [InlineData(false, TestDisplayName = "RevisionTree_OverlappingRevisions_DisplaysNewestFiles_OldCompletesFirst", Label = "")]
        [InlineData(true, TestDisplayName = "RevisionTree_OverlappingRevisions_DisplaysNewestFiles_NewCompletesFirst", Label = "")]
        public async Task RevisionTree_OverlappingRevisions_DisplaysNewestFiles(bool newestCompletesFirst)
        {
            using var directory = new TestDirectory();
            var model = CreateModel(directory);
            var tree = new Views.RevisionFileTreeView { DataContext = model };
            model.SelectRevision("old");
            tree.Revision = "old";
            Assert.Equal(new[] { "old" }, model.Requests);

            model.SelectRevision("new");
            tree.Revision = "new";
            if (newestCompletesFirst)
            {
                Assert.Equal(new[] { "old", "new" }, model.Requests);
                model.Complete("new", "new.txt");
                await DrainDispatcher();
                Assert.Equal(new[] { "new.txt" }, tree.Rows.Select(row => row.Backend.Path));
                model.Complete("old", "old.txt");
            }
            else
            {
                model.Complete("old", "old.txt");
                await DrainDispatcher();
                Assert.Equal(new[] { "old", "new" }, model.Requests);
                Assert.DoesNotContain(tree.Rows, row => row.Backend.Path == "old.txt");
                model.Complete("new", "new.txt");
            }

            await DrainDispatcher();
            Assert.Equal(new[] { "new.txt" }, tree.Rows.Select(row => row.Backend.Path));
            // Loading the finished control must retain its latest tree, without a duplicate request.
            var window = ControlTestHost.Create(tree);
            try
            {
                ControlTestHost.Show(window);
                Assert.Equal(new[] { "old", "new" }, model.Requests);
                Assert.Equal(new[] { "new.txt" }, tree.Rows.Select(row => row.Backend.Path));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTheory]
        [InlineData(false, TestDisplayName = "RevisionTree_ObsoleteLoad_DoesNotRepopulateClearedView_NullRevision", Label = "")]
        [InlineData(true, TestDisplayName = "RevisionTree_ObsoleteLoad_DoesNotRepopulateClearedView_InactiveFilesTab", Label = "")]
        public async Task RevisionTree_ObsoleteLoad_DoesNotRepopulateClearedView(bool inactiveTab)
        {
            using var directory = new TestDirectory();
            var model = CreateModel(directory);
            var tree = new Views.RevisionFileTreeView { DataContext = model };
            model.SelectRevision("old");
            tree.Revision = "old";
            if (inactiveTab)
                model.ActiveTabIndex = 0;
            model.SelectRevision(inactiveTab ? "new" : null);
            tree.Revision = inactiveTab ? "new" : string.Empty;
            model.Complete("old", "old.txt");

            await DrainDispatcher();

            Assert.Empty(tree.Rows);
            Assert.Equal(new[] { "old" }, model.Requests);
        }

        private static ControlledCommitDetail CreateModel(TestDirectory directory) =>
            new(new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git")));

        private static async Task DrainDispatcher() =>
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

        private sealed class ControlledCommitDetail(ViewModels.Repository repository)
            : ViewModels.CommitDetail(repository, new ViewModels.CommitDetailSharedData { ActiveTabIndex = 2 })
        {
            public List<string> Requests { get; } = [];

            public void SelectRevision(string? revision)
            {
                // Isolate the tree's revision lifecycle from unrelated commit-message/signature queries.
                typeof(ViewModels.CommitDetail).GetField("_commit", BindingFlags.Instance | BindingFlags.NonPublic)!
                    .SetValue(this, revision == null ? null : new Models.Commit { SHA = revision });
            }

            public override Task<List<Models.Object>> GetRevisionFilesUnderFolderAsync(string parentFolder)
            {
                Assert.Null(parentFolder);
                Requests.Add(Commit.SHA);
                if (_loads.TryGetValue(Commit.SHA, out var pending))
                    return pending.Task;

                var completion = new TaskCompletionSource<List<Models.Object>>();
                _loads.Add(Commit.SHA, completion);
                return completion.Task;
            }

            public void Complete(string revision, params string[] paths) =>
                _loads[revision].TrySetResult(paths.Select(path => new Models.Object { Type = Models.ObjectType.Blob, Path = path, SHA = new string('1', 40) }).ToList());

            private readonly Dictionary<string, TaskCompletionSource<List<Models.Object>>> _loads = [];
        }
    }
}
