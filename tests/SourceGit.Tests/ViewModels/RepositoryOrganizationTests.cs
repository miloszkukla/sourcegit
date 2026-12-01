using Avalonia.Collections;
using Avalonia.Headless.NUnit;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class RepositoryOrganizationTests
    {
        [Test]
        public void Preferences_FindOrAddRepositoryNormalizesReusesAndMovesOnlyWhenRequested()
        {
            var preferences = new ViewModels.Preferences();
            var first = preferences.FindOrCreateGroupRecursive("Work/First");
            var second = preferences.FindOrCreateGroupRecursive("Work/Second");
            var node = preferences.FindOrAddNodeByRepositoryPath("C:\\code\\repo\\", first, false, false);
            node.Name = "Friendly repository";
            node.Bookmark = 3;

            var reused = preferences.FindOrAddNodeByRepositoryPath("C:/code/repo/", second, false, false);

            Assert.That(reused, Is.SameAs(node));
            Assert.That(node.Id, Is.EqualTo("C:/code/repo"));
            Assert.That(node.IsRepository, Is.True);
            Assert.That(node.Name, Is.EqualTo("Friendly repository"));
            Assert.That(node.Bookmark, Is.EqualTo(3));
            Assert.That(first.SubNodes, Is.EqualTo(new[] { node }));
            Assert.That(second.SubNodes, Is.Empty);

            Assert.That(preferences.FindOrAddNodeByRepositoryPath("C:/code/repo", second, true, false), Is.SameAs(node));
            preferences.MoveNode(node, second, false);
            Assert.That(first.SubNodes, Is.Empty);
            Assert.That(second.SubNodes, Is.EqualTo(new[] { node }));
            Assert.That(preferences.FindNode("C:/code/repo"), Is.SameAs(node));
        }

        [Test]
        public void Preferences_GroupMoveAndRemoveKeepNestedCollectionsSorted()
        {
            var preferences = new ViewModels.Preferences();
            var group10 = preferences.FindOrCreateGroupRecursive("Group10/Child");
            var group2 = preferences.FindOrCreateGroupRecursive("Group2");
            Assert.That(group2.IsExpanded, Is.True);
            Assert.That(group2.IsRepository, Is.False);
            Assert.That(preferences.FindOrCreateGroupRecursive("Group10/Child"), Is.SameAs(group10));
            var repo10 = preferences.FindOrAddNodeByRepositoryPath("/repos/repo10", null, false, false);
            var repo2 = preferences.FindOrAddNodeByRepositoryPath("/repos/repo2", null, false, false);
            Assert.That(preferences.RepositoryNodes.Select(x => x.Name), Is.EqualTo(new[] { "Group2", "Group10", "repo2", "repo10" }));

            preferences.MoveNode(repo10, group10, false);
            preferences.MoveNode(repo2, group10, false);
            Assert.That(group10.SubNodes, Is.EqualTo(new[] { repo2, repo10 }));
            Assert.That(preferences.RepositoryNodes.Select(x => x.Name), Is.EqualTo(new[] { "Group2", "Group10" }));
            preferences.RemoveNode(repo2, false);
            Assert.That(group10.SubNodes, Is.EqualTo(new[] { repo10 }));
            Assert.That(preferences.FindNode(repo2.Id), Is.Null);
            Assert.That(preferences.FindNode(group2.Id), Is.SameAs(group2));
            preferences.MoveNode(repo10, null, false);
            Assert.That(group10.SubNodes, Is.Empty);
            Assert.That(preferences.RepositoryNodes.Select(x => x.Name), Is.EqualTo(new[] { "Group2", "Group10", "repo10" }));
        }

        [Test]
        public void Preferences_ActiveWorkspaceUsesMarkedWorkspaceOrActivatesFirst()
        {
            var first = new ViewModels.Workspace { Name = "first" };
            var second = new ViewModels.Workspace { Name = "second", IsActive = true };
            var preferences = new ViewModels.Preferences { Workspaces = [first, second] };

            Assert.That(preferences.GetActiveWorkspace(), Is.SameAs(second));
            Assert.That(first.IsActive, Is.False);
            second.IsActive = false;
            Assert.That(preferences.GetActiveWorkspace(), Is.SameAs(first));
            Assert.That(first.IsActive, Is.True);
            Assert.That(second.IsActive, Is.False);
        }

        [AvaloniaTest]
        public void Welcome_FilterMatchesNamesPathsAndGroupsThenClearingRestoresVisibility()
        {
            using var state = new TestPreferencesScope();
            var alpha = Repo("Alpha", "/repos/ui");
            var beta = Repo("Beta", "/repos/special/backend");
            var tools = Group("Tools", alpha, beta);
            var other = Repo("Other", "/repos/other");
            state.Preferences.RepositoryNodes = [tools, other];
            var welcome = ViewModels.Welcome.Instance;
            welcome.Refresh();

            welcome.SearchFilter = "ALPHA";
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools, alpha }));
            Assert.That(beta.IsVisible, Is.False);
            welcome.SearchFilter = "SPECIAL";
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools, beta }));
            welcome.SearchFilter = "tools";
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools, alpha, beta }));
            Assert.That(alpha.IsVisible && beta.IsVisible, Is.True);
            tools.IsExpanded = false;
            welcome.Refresh();
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools }));
            Assert.That(tools.IsExpanded, Is.False);
            welcome.SearchFilter = "absent";
            Assert.That(welcome.Rows, Is.Empty);
            welcome.SearchFilter = "  ";
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools, other }));
            Assert.That(new[] { tools, alpha, beta, other }.Select(x => x.IsVisible), Is.All.True);
            tools.IsExpanded = true;
            welcome.ClearSearchFilter();
            Assert.That(welcome.Rows, Is.EqualTo(new[] { tools, alpha, beta, other }));
        }

        [AvaloniaTest]
        public void Welcome_CollapseRemovesOnlyDescendantsAndReopensNestedExpansion()
        {
            using var state = new TestPreferencesScope();
            var repository = Repo("Repository", "/repos/work");
            var nested = Group("Nested", repository);
            var root = Group("Root", nested);
            var last = Repo("Last", "/repos/last");
            state.Preferences.RepositoryNodes = [root, last];
            var welcome = ViewModels.Welcome.Instance;
            welcome.Refresh();
            Assert.That(welcome.Rows.Select(x => (x.Name, x.Depth)), Is.EqualTo(new[] { ("Root", 0), ("Nested", 1), ("Repository", 2), ("Last", 0) }));

            welcome.ToggleNodeIsExpanded(root);
            Assert.That(welcome.Rows, Is.EqualTo(new[] { root, last }));
            Assert.That(nested.IsExpanded, Is.True);
            welcome.ToggleNodeIsExpanded(root);
            Assert.That(welcome.Rows, Is.EqualTo(new[] { root, nested, repository, last }));
            Assert.That(welcome.FindNodeById(repository.Id), Is.SameAs(repository));
            Assert.That(welcome.FindParentGroup(repository), Is.SameAs(nested));
            Assert.That(welcome.FindParentGroup(root), Is.Null);
            Assert.That(welcome.FindNodeById("missing"), Is.Null);
        }

        [AvaloniaTest]
        public void ConfigureWorkspace_ReorderKeepsBothCollectionsInSyncAndProtectsActiveWorkspace()
        {
            using var state = new TestPreferencesScope();
            var first = new ViewModels.Workspace { Name = "first", IsActive = true };
            var second = new ViewModels.Workspace { Name = "second" };
            var third = new ViewModels.Workspace { Name = "third" };
            state.Preferences.Workspaces = [first, second, third];
            var configure = new ViewModels.ConfigureWorkspace { Selected = second };

            configure.MoveSelectedUp();
            AssertWorkspaceOrder(configure, state.Preferences, second, first, third);
            configure.MoveSelectedUp();
            AssertWorkspaceOrder(configure, state.Preferences, second, first, third);
            configure.MoveSelectedDown();
            configure.MoveSelectedDown();
            configure.MoveSelectedDown();
            AssertWorkspaceOrder(configure, state.Preferences, first, third, second);

            configure.Selected = first;
            Assert.That(configure.CanDeleteSelected, Is.False);
            configure.Delete();
            AssertWorkspaceOrder(configure, state.Preferences, first, third, second);
            configure.Selected = third;
            Assert.That(configure.CanDeleteSelected, Is.True);
            configure.Delete();
            AssertWorkspaceOrder(configure, state.Preferences, first, second);

            configure.Add();
            var added = configure.Selected;
            Assert.That(added, Is.Not.SameAs(first).And.Not.SameAs(second));
            Assert.That(added.IsActive, Is.False);
            Assert.That(configure.CanDeleteSelected, Is.True);
            AssertWorkspaceOrder(configure, state.Preferences, first, second, added);
        }

        private static void AssertWorkspaceOrder(ViewModels.ConfigureWorkspace configure, ViewModels.Preferences preferences, params ViewModels.Workspace[] expected)
        {
            Assert.That(configure.Workspaces, Is.EqualTo(expected));
            Assert.That(preferences.Workspaces, Is.EqualTo(expected));
        }

        private static ViewModels.RepositoryNode Repo(string name, string path) => new() { Id = path, Name = name, IsRepository = true };
        private static ViewModels.RepositoryNode Group(string name, params ViewModels.RepositoryNode[] nodes) => new()
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            IsExpanded = true,
            SubNodes = nodes.ToList(),
        };
    }

    internal sealed class TestPreferencesScope : IDisposable
    {
        public ViewModels.Preferences Preferences { get; } = ViewModels.Preferences.Instance;

        public TestPreferencesScope()
        {
            var welcome = ViewModels.Welcome.Instance;
            _nodes = Preferences.RepositoryNodes;
            _workspaces = Preferences.Workspaces;
            _actions = Preferences.CustomActions;
            _filter = welcome.SearchFilter;
            Preferences.RepositoryNodes = [];
            Preferences.Workspaces = [new ViewModels.Workspace { Name = "Test", IsActive = true }];
            Preferences.CustomActions = [];
            welcome.ClearSearchFilter();
            welcome.Refresh();
        }

        public void Dispose()
        {
            Preferences.RepositoryNodes = _nodes;
            Preferences.Workspaces = _workspaces;
            Preferences.CustomActions = _actions;
            ViewModels.Welcome.Instance.SearchFilter = _filter;
            ViewModels.Welcome.Instance.Refresh();
        }

        private readonly List<ViewModels.RepositoryNode> _nodes;
        private readonly List<ViewModels.Workspace> _workspaces;
        private readonly AvaloniaList<Models.CustomAction> _actions;
        private readonly string _filter;
    }
}
