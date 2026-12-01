using System.Collections;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    public class TreeStateTests
    {
        [Test]
        public void ChangeTree_BuildSortsFoldersBeforeFilesNumericallyAndAssignsDepths()
        {
            var changes = Changes("file10.txt", "src/file10.cs", "folder2/nested/a.txt", "file2.txt", "src/file2.cs", "folder10/a.txt");

            var tree = ViewModels.ChangeTreeNode.Build(changes, [], false);

            Assert.That(tree.Select(x => x.FullPath), Is.EqualTo(new[] { "folder2", "folder10", "src", "file2.txt", "file10.txt" }));
            Assert.That(FlattenChanges(tree).Select(x => (x.FullPath, x.Depth)), Is.EqualTo(new[]
            {
                ("folder2", 0), ("folder2/nested", 1), ("folder2/nested/a.txt", 2),
                ("folder10", 0), ("folder10/a.txt", 1),
                ("src", 0), ("src/file2.cs", 1), ("src/file10.cs", 1), ("file2.txt", 0), ("file10.txt", 0),
            }));
            Assert.That(FlattenChanges(tree).Where(x => !x.IsFolder).Select(x => x.Change), Is.EquivalentTo(changes));
            Assert.That(ViewModels.ChangeTreeNode.Build([], [], false), Is.Empty);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ChangeTree_CompactsOnlySingleFolderChainsAndPreservesFoldState(bool compact)
        {
            var changes = Changes("src/features/a.cs", "other/child/a.txt", "other/root.txt");

            var tree = ViewModels.ChangeTreeNode.Build(changes, ["src/features"], compact);
            var src = tree.Single(x => x.FullPath.StartsWith("src", StringComparison.Ordinal));
            var other = tree.Single(x => x.FullPath == "other");

            Assert.That(src.FullPath, Is.EqualTo(compact ? "src/features" : "src"));
            Assert.That(src.DisplayName, Is.EqualTo(compact ? "src / features" : "src"));
            Assert.That(src.IsExpanded, Is.EqualTo(!compact));
            Assert.That(src.Children[0].FullPath, Is.EqualTo(compact ? "src/features/a.cs" : "src/features"));
            Assert.That(src.Children[0].Depth, Is.EqualTo(1));
            if (!compact)
                Assert.That(src.Children[0].IsExpanded, Is.False);
            Assert.That(other.Children.Select(x => x.FullPath), Is.EqualTo(new[] { "other/child", "other/root.txt" }));
        }

        [Test]
        public void ChangeSelection_OverlappingFolderAndLeafNodesAreUniqueAndRetainFolderIntent()
        {
            var changes = Changes("src/a.cs", "src/nested/b.cs", "readme.md");
            var folder = ViewModels.ChangeTreeNode.Build(changes, [], false)[0];
            var leaf = FlattenChanges([folder]).Single(x => x.FullPath == "src/a.cs");

            var selection = new ViewModels.ChangeSelection(new ArrayList { folder, leaf });
            var onlyFolder = new ViewModels.ChangeSelection(new ArrayList { folder });

            Assert.That(selection.Changes, Is.EquivalentTo(changes.Take(2)));
            Assert.That(selection.Count, Is.EqualTo(2));
            Assert.That(selection.HasFolder, Is.True);
            Assert.That(selection.IsSingleFolder, Is.False);
            Assert.That(onlyFolder.IsSingleFolder, Is.True);
            Assert.That(onlyFolder.SingleFolderPath, Is.EqualTo("src"));
            Assert.That(onlyFolder.Changes, Is.EquivalentTo(changes.Take(2)));
            Assert.That(new ViewModels.ChangeSelection(null).Changes, Is.Empty);
        }

        [Test]
        public void ChangeSelection_ReorderedFilesAreUnchangedButFolderIntentDiffers()
        {
            var changes = Changes("src/a.cs", "src/b.cs");
            var selected = new ViewModels.ChangeSelection(changes);
            var reverse = new ViewModels.ChangeSelection(changes.AsEnumerable().Reverse().ToArray());
            var folder = ViewModels.ChangeTreeNode.Build(changes, [], false)[0];

            Assert.That(selected.IsChanged(reverse), Is.False);
            Assert.That(selected.IsChanged(new ViewModels.ChangeSelection(new ArrayList { folder })), Is.True);
            Assert.That(selected.IsChanged(new ViewModels.ChangeSelection(Changes("src/a.cs", "src/b.cs"))), Is.True);
            Assert.That(selected.IsChanged(null), Is.True);
        }

        [Test]
        public void BranchTree_BuildPreservesExpandedFoldersAndRevealsCurrentBranch()
        {
            var builder = new ViewModels.BranchTreeNode.Builder(Models.BranchSortMode.Name, Models.BranchSortMode.Name);
            builder.SetExpandedNodes(["refs/heads/saved", "refs/heads/removed"]);
            var current = Branch("feature/nested/current", 4);
            current.IsCurrent = true;

            builder.Run([Branch("saved/one", 1), Branch("feature/other", 2), current, Branch("closed/one", 3)], [], false);

            var nodes = FlattenBranches(builder.Locals).ToDictionary(x => x.Path);
            Assert.That(nodes["refs/heads/saved"].IsExpanded, Is.True);
            Assert.That(nodes["refs/heads/feature"].IsExpanded, Is.True);
            Assert.That(nodes["refs/heads/feature/nested"].IsExpanded, Is.True);
            Assert.That(nodes["refs/heads/closed"].IsExpanded, Is.False);
            Assert.That(nodes["refs/heads/feature"].Counter, Is.EqualTo(2));
            Assert.That(nodes["refs/heads/feature"].BranchesCount, Is.EqualTo("(2)"));
            Assert.That(nodes["refs/heads/feature/nested/current"].Backend, Is.SameAs(current));
            Assert.That(nodes["refs/heads/feature/nested/current"].IsCurrent, Is.True);
            Assert.That(builder.InvalidExpandedNodes, Is.EqualTo(new[] { "refs/heads/removed" }));
        }

        [TestCase(Models.BranchSortMode.Name)]
        [TestCase(Models.BranchSortMode.CommitterDate)]
        public void BranchTree_BuildSortsGroupsAndLeavesByConfiguredMode(Models.BranchSortMode mode)
        {
            var builder = new ViewModels.BranchTreeNode.Builder(mode, mode);
            builder.Run([Branch("release10", 3), Branch("release2", 2), Branch("feature/z", 4), Branch("feature/a", 1), Branch("fix/b", 6)],
                [new Models.Remote { Name = "zeta" }, new Models.Remote { Name = "alpha" }], false);

            Assert.That(builder.Locals.Select(x => x.Name), Is.EqualTo(mode == Models.BranchSortMode.Name
                ? new[] { "feature", "fix", "release2", "release10" }
                : new[] { "fix", "feature", "release10", "release2" }));
            Assert.That(builder.Locals.Single(x => x.Name == "feature").Children.Select(x => x.Name), Is.EqualTo(mode == Models.BranchSortMode.Name
                ? new[] { "a", "z" }
                : new[] { "z", "a" }));
            Assert.That(builder.Remotes.Select(x => x.Name), Is.EqualTo(mode == Models.BranchSortMode.Name
                ? new[] { "alpha", "zeta" }
                : new[] { "zeta", "alpha" }));

            var tie = new ViewModels.BranchTreeNode.Builder(mode, mode);
            tie.Run([Branch("topic10", 8), Branch("topic2", 8)], [], true);
            Assert.That(tie.Locals.Select(x => x.Name), Is.EqualTo(new[] { "topic2", "topic10" }));
        }

        [Test]
        public void BranchTree_BuildAttachesOnlyConfiguredRemoteBranches()
        {
            var known = Branch("feature/work", 5, "origin");
            var builder = new ViewModels.BranchTreeNode.Builder(Models.BranchSortMode.Name, Models.BranchSortMode.Name);

            builder.Run([Branch("main", 1), known, Branch("main", 2, "missing")], [new Models.Remote { Name = "origin" }], true);

            Assert.That(builder.Locals.Select(x => x.Path), Is.EqualTo(new[] { "refs/heads/main" }));
            var remote = builder.Remotes.Single();
            Assert.That(remote.Path, Is.EqualTo("refs/remotes/origin"));
            Assert.That(remote.IsExpanded, Is.True);
            Assert.That(remote.Counter, Is.EqualTo(1));
            Assert.That(remote.Children.Single().IsExpanded, Is.True);
            Assert.That(FlattenBranches(remote.Children).Select(x => x.Path), Is.EqualTo(new[] { "refs/remotes/origin/feature", "refs/remotes/origin/feature/work" }));
            Assert.That(remote.Children.Single().Children.Single().Backend, Is.SameAs(known));
        }

        [Test]
        public void TagTree_ExpandCollapseAndRebuildPreserveVisibleExpansion()
        {
            var tags = Tags("loose", "releases/v1/tag1", "releases/v1/tag2", "releases/v2", "z-last");
            var tree = ViewModels.TagCollectionAsTree.Build(tags, null);
            Assert.That(tree.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "releases", "loose", "z-last" }));
            var root = tree.Tree[0];
            tree.ToggleExpand(root);
            var nested = root.Children.Single(x => x.FullPath == "releases/v1");
            tree.ToggleExpand(nested);
            Assert.That(tree.Rows.Select(x => (x.FullPath, x.Depth)), Is.EqualTo(new[]
            {
                ("releases", 0), ("releases/v1", 1), ("releases/v1/tag1", 2), ("releases/v1/tag2", 2), ("releases/v2", 1), ("loose", 0), ("z-last", 0),
            }));

            tree.ToggleExpand(root);
            Assert.That(tree.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "releases", "loose", "z-last" }));
            tree.ToggleExpand(root);
            Assert.That(tree.Rows.Count, Is.EqualTo(7));
            tags.Add(new Models.Tag { Name = "releases/v1/tag3" });
            var rebuilt = ViewModels.TagCollectionAsTree.Build(tags, tree);

            Assert.That(rebuilt.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "releases", "releases/v1", "releases/v1/tag1", "releases/v1/tag2", "releases/v1/tag3", "releases/v2", "loose", "z-last" }));
            Assert.That(rebuilt.Tree[0].Counter, Is.EqualTo(4));
            Assert.That(rebuilt.Tree[0].Children[0].Counter, Is.EqualTo(3));
            Assert.That(ViewModels.TagCollectionAsTree.Build([], null).Rows, Is.Empty);
        }

        [Test]
        public void TagTree_ClearSelectionResetsHiddenDescendantsAndFiltersOnlyLeaves()
        {
            var tree = ViewModels.TagCollectionAsTree.Build(Tags("releases/one", "releases/two"), null);
            var root = tree.Tree[0];
            tree.ToggleExpand(root);
            var selected = root.Children[0];
            tree.UpdateSelection(new ArrayList { selected });
            Assert.That(selected.IsSelected, Is.True);
            tree.ToggleExpand(root);
            tree.ClearSelection();
            Assert.That(selected.IsSelected, Is.False);

            root.FilterMode = Models.FilterMode.Excluded;
            root.Children[1].FilterMode = Models.FilterMode.Excluded;
            root.UpdateFilterMode(new Dictionary<string, Models.FilterMode> { ["releases/one"] = Models.FilterMode.Included });
            Assert.That(root.FilterMode, Is.EqualTo(Models.FilterMode.Excluded));
            Assert.That(root.Children.Select(x => x.FilterMode), Is.EqualTo(new[] { Models.FilterMode.Included, Models.FilterMode.None }));
        }

        [Test]
        public void TagList_SelectionUpdatesAndClearsContiguousGroups()
        {
            var list = new ViewModels.TagCollectionAsList(Tags("one", "two", "three", "four"));
            list.UpdateSelection(new ArrayList { list.TagItems[0], list.TagItems[1], list.TagItems[3] });

            Assert.That(list.TagItems.Select(x => x.IsSelected), Is.EqualTo(new[] { true, true, false, true }));
            Assert.That(list.TagItems.Select(x => (x.CornerRadius.TopLeft, x.CornerRadius.BottomLeft)),
                Is.EqualTo(new[] { (4.0, 0.0), (0.0, 4.0), (4.0, 4.0), (4.0, 4.0) }));
            list.ClearSelection();
            Assert.That(list.TagItems.Select(x => x.IsSelected), Is.All.False);
            Assert.That(list.TagItems.Select(x => x.CornerRadius), Is.All.EqualTo(new Avalonia.CornerRadius(4)));
        }

        [Test]
        public void SubmoduleTree_ExpandCollapseAndRebuildPreserveRowsAndDirtyLeaves()
        {
            var modules = new List<Models.Submodule>
            {
                new() { Path = "loose" },
                new() { Path = "vendor/tools/a", Status = Models.SubmoduleStatus.Modified },
                new() { Path = "vendor/tools/b", Status = Models.SubmoduleStatus.NotInited },
                new() { Path = "vendor/c" },
            };
            var tree = ViewModels.SubmoduleCollectionAsTree.Build(modules, null);
            var root = tree.Tree[0];
            tree.ToggleExpand(root);
            tree.ToggleExpand(root.Children[0]);
            Assert.That(tree.Rows.Select(x => (x.FullPath, x.Depth)), Is.EqualTo(new[]
            {
                ("vendor", 0), ("vendor/tools", 1), ("vendor/tools/a", 2), ("vendor/tools/b", 2), ("vendor/c", 1), ("loose", 0),
            }));
            Assert.That(tree.Rows.Where(x => !x.IsFolder).Select(x => x.IsDirty), Is.EqualTo(new[] { true, false, false, false }));

            tree.ToggleExpand(root);
            Assert.That(tree.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "vendor", "loose" }));
            tree.ToggleExpand(root);
            modules.Add(new Models.Submodule { Path = "vendor/tools/d" });
            var rebuilt = ViewModels.SubmoduleCollectionAsTree.Build(modules, tree);
            Assert.That(rebuilt.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "vendor", "vendor/tools", "vendor/tools/a", "vendor/tools/b", "vendor/tools/d", "vendor/c", "loose" }));
            Assert.That(rebuilt.Tree[0].Counter, Is.EqualTo(4));
            Assert.That(rebuilt.Tree[0].Children[0].Counter, Is.EqualTo(3));
            Assert.That(rebuilt.Rows.Single(x => x.FullPath == "vendor/tools/a").Module, Is.SameAs(modules[1]));
            Assert.That(ViewModels.SubmoduleCollectionAsTree.Build([], null).Rows, Is.Empty);
        }

        private static List<Models.Change> Changes(params string[] paths) => paths.Select(path => new Models.Change { Path = path }).ToList();
        private static List<Models.Tag> Tags(params string[] names) => names.Select(name => new Models.Tag { Name = name }).ToList();

        private static Models.Branch Branch(string name, ulong date, string? remote = null) => new()
        {
            Name = name,
            FullName = remote == null ? $"refs/heads/{name}" : $"refs/remotes/{remote}/{name}",
            IsLocal = remote == null,
            Remote = remote ?? string.Empty,
            CommitterDate = date,
            Head = new string('1', 40),
        };

        private static IEnumerable<ViewModels.ChangeTreeNode> FlattenChanges(IEnumerable<ViewModels.ChangeTreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                yield return node;
                foreach (var child in FlattenChanges(node.Children))
                    yield return child;
            }
        }

        private static IEnumerable<ViewModels.BranchTreeNode> FlattenBranches(IEnumerable<ViewModels.BranchTreeNode> nodes)
        {
            foreach (var node in nodes)
            {
                yield return node;
                foreach (var child in FlattenBranches(node.Children))
                    yield return child;
            }
        }
    }
}
