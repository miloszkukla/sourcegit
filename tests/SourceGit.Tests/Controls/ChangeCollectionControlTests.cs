using System.Collections;

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ChangeCollectionControlTests
    {
        [AvaloniaTest]
        public void ChangeView_SwitchesTreeGridListWithoutLosingSelectedChanges()
        {
            var changes = Changes("src/a.cs", "src/b.cs", "readme.md");
            var view = new Views.ChangeCollectionView
            {
                Changes = changes,
                Selection = new ViewModels.ChangeSelection(new[] { changes[0], changes[2] }),
            };
            var window = ControlTestHost.Create(view);
            try
            {
                ControlTestHost.Show(window);
                foreach (var mode in new[] { Models.ChangeViewMode.Tree, Models.ChangeViewMode.Grid, Models.ChangeViewMode.List, Models.ChangeViewMode.Tree })
                {
                    view.ViewMode = mode;
                    ControlTestHost.Layout(window);
                    var selected = view.Content switch
                    {
                        ViewModels.ChangeCollectionAsTree tree => tree.SelectedRows.Select(x => x.Change),
                        ViewModels.ChangeCollectionAsGrid grid => grid.SelectedChanges,
                        ViewModels.ChangeCollectionAsList list => list.SelectedChanges,
                        _ => throw new AssertionException("Expected a change collection for the selected mode."),
                    };
                    Assert.That(selected, Is.EquivalentTo(new[] { changes[0], changes[2] }), mode.ToString());
                    var displayed = view.Content switch
                    {
                        ViewModels.ChangeCollectionAsTree tree => tree.Rows.Where(x => !x.IsFolder).Select(x => x.Change),
                        ViewModels.ChangeCollectionAsGrid grid => grid.Changes,
                        ViewModels.ChangeCollectionAsList list => list.Changes,
                        _ => throw new AssertionException("Expected all changes to remain displayed."),
                    };
                    Assert.That(displayed, Is.EquivalentTo(changes));
                    Assert.That(view.Selection.Changes, Is.EquivalentTo(new[] { changes[0], changes[2] }));
                    var container = view.GetVisualDescendants().OfType<Views.ChangeCollectionContainer>().Single();
                    Assert.That(container.SelectedItems, Has.Count.EqualTo(2));
                }

                view.Selection = new ViewModels.ChangeSelection(null);
                ControlTestHost.Layout(window);
                Assert.That(((ViewModels.ChangeCollectionAsTree)view.Content!).SelectedRows, Is.Empty);
                Assert.That(view.GetVisualDescendants().OfType<Views.ChangeCollectionContainer>().Single().SelectedItems, Is.Empty);
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void ChangeView_RefreshPreservesCollapsedFoldersAndEmptyInputClearsContent()
        {
            var view = new Views.ChangeCollectionView { Changes = Changes("src/nested/a.cs", "src/b.cs", "readme.md") };
            var original = (ViewModels.ChangeCollectionAsTree)view.Content!;
            var nested = original.Rows.Single(x => x.FullPath == "src/nested");
            view.ToggleNodeIsExpanded(nested);

            view.Changes = Changes("src/nested/a.cs", "src/nested/new.cs", "src/b.cs", "readme.md");

            var updated = (ViewModels.ChangeCollectionAsTree)view.Content!;
            Assert.That(updated.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "src", "src/nested", "src/b.cs", "readme.md" }));
            Assert.That(updated.Rows.Single(x => x.FullPath == "src/nested").IsExpanded, Is.False);
            Assert.That(updated.Tree[0].Children[0].Children.Select(x => x.FullPath), Is.EqualTo(new[] { "src/nested/a.cs", "src/nested/new.cs" }));
            view.Changes = [];
            Assert.That(view.Content, Is.Null);
        }

        [AvaloniaTest]
        public void ChangeTree_ArrowKeysExpandAndNavigateParentsWithoutLosingSelection()
        {
            var view = new Views.ChangeCollectionView { Changes = Changes("src/a.cs", "src/b.cs", "readme.md") };
            var tree = (ViewModels.ChangeCollectionAsTree)view.Content!;
            var folder = tree.Tree[0];
            view.ToggleNodeIsExpanded(folder);
            var window = ControlTestHost.Create(view);
            try
            {
                ControlTestHost.Show(window);
                var list = view.GetVisualDescendants().OfType<Views.ChangeCollectionContainer>().Single();
                list.SelectedItem = folder;
                Assert.That(list.Focus(), Is.True);

                ControlTestHost.Press(window, Key.Right);
                Assert.That(folder.IsExpanded, Is.True);
                Assert.That(tree.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "src", "src/a.cs", "src/b.cs", "readme.md" }));
                Assert.That(list.SelectedItem, Is.SameAs(folder));
                ControlTestHost.Press(window, Key.Right);
                Assert.That(list.SelectedItem, Is.SameAs(folder.Children[0]));
                Assert.That(view.Selection.Changes, Is.EqualTo(new[] { folder.Children[0].Change }));
                ControlTestHost.Press(window, Key.Left);
                Assert.That(list.SelectedItem, Is.SameAs(folder));
                Assert.That(view.Selection.IsSingleFolder, Is.True);
                Assert.That(view.Selection.SingleFolderPath, Is.EqualTo("src"));
                ControlTestHost.Press(window, Key.Left);
                Assert.That(folder.IsExpanded, Is.False);
                Assert.That(tree.Rows.Select(x => x.FullPath), Is.EqualTo(new[] { "src", "readme.md" }));
                Assert.That(list.SelectedItem, Is.SameAs(folder));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(Models.ChangeViewMode.Tree)]
        [TestCase(Models.ChangeViewMode.Grid)]
        [TestCase(Models.ChangeViewMode.List)]
        public void ChangeView_NextChangeSkipsRemovedSelectionAndWrapsAtEnd(Models.ChangeViewMode mode)
        {
            var changes = Changes("a", "b", "c", "d");
            var view = new Views.ChangeCollectionView { ViewMode = mode, Changes = changes };
            Assert.That(view.GetNextChangeWithoutSelection(), Is.SameAs(changes[0]));
            view.Selection = new ViewModels.ChangeSelection(new[] { changes[1], changes[2] });
            Assert.That(view.GetNextChangeWithoutSelection(), Is.SameAs(changes[3]));
            view.Selection = new ViewModels.ChangeSelection(new[] { changes[3] });
            Assert.That(view.GetNextChangeWithoutSelection(), Is.SameAs(changes[0]));
            view.Selection = new ViewModels.ChangeSelection(changes);
            Assert.That(view.GetNextChangeWithoutSelection(), Is.Null);
            view.Changes = [];
            view.Selection = new ViewModels.ChangeSelection(null);
            Assert.That(view.GetNextChangeWithoutSelection(), Is.Null);
        }

        [AvaloniaTest]
        public void ChangeView_NextChangeRetainsSelectedConflicts()
        {
            var changes = Changes("a", "conflict", "z");
            changes[1].WorkTree = Models.ChangeState.Conflicted;
            var view = new Views.ChangeCollectionView
            {
                Changes = changes,
                Selection = new ViewModels.ChangeSelection(new ArrayList { changes[0], changes[1] }),
            };

            Assert.That(view.GetNextChangeWithoutSelection(), Is.SameAs(changes[1]));
        }

        private static List<Models.Change> Changes(params string[] paths) =>
            paths.Select(path => new Models.Change { Path = path, WorkTree = Models.ChangeState.Modified }).ToList();
    }

    internal static class ControlTestHost
    {
        public static Views.ChromelessWindow Create(Control content) => new() { Width = 800, Height = 500, Content = content };

        public static void Show(Window window)
        {
            window.Show();
            Layout(window);
        }

        public static void Layout(Window window)
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }

        public static void Press(Window window, Key key)
        {
            window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            Layout(window);
        }
    }
}
