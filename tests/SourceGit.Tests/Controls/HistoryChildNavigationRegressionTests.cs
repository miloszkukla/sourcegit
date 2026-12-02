using System.Reflection;

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class HistoryChildNavigationRegressionTests
    {
        [AvaloniaFact]
        public void Histories_AltUpFromRoot_SelectsVisibleChildAndParentShortcutReturns()
        {
            using var directory = new TestDirectory();
            var repository = new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git"));
            var root = new Models.Commit { SHA = new string('1', 40), Subject = "root" };
            var child = new Models.Commit { SHA = new string('2', 40), Subject = "child", Parents = [root.SHA] };
            var unrelated = new Models.Commit { SHA = new string('3', 40), Subject = "unrelated" };
            var model = new ViewModels.Histories(repository) { Commits = [unrelated, child, root] };
            // Navigation is under test; avoid starting unrelated commit-detail queries.
            typeof(ViewModels.Histories).GetField("_ignoreSelectionChange", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, true);
            var view = new Views.Histories { DataContext = model };
            var list = view.FindControl<Views.HistoriesCommitList>("CommitListContainer")!;
            // The navigation fixture does not start the application's remote avatar service.
            ((DataGridTemplateColumn)list.Columns[1]).CellTemplate = new FuncDataTemplate<Models.Commit>((commit, _) =>
                new TextBlock { Text = commit.Author.Name });
            var window = ControlTestHost.Create(view);
            try
            {
                ControlTestHost.Show(window);
                list.SelectedItem = root;
                Assert.True(list.Focus());
                ControlTestHost.Layout(window);

                Press(window, PhysicalKey.ArrowUp);

                Assert.Same(child, Assert.Single(model.SelectedCommits));
                Assert.Same(child, list.SelectedItem);
                Press(window, PhysicalKey.ArrowDown);
                Assert.Same(root, Assert.Single(model.SelectedCommits));
                Assert.Same(root, list.SelectedItem);
                Press(window, PhysicalKey.ArrowDown);
                Assert.Same(root, list.SelectedItem);

                list.SelectedItem = unrelated;
                Press(window, PhysicalKey.ArrowUp);
                Assert.Same(unrelated, list.SelectedItem);
            }
            finally
            {
                window.Close();
            }
        }

        private static void Press(Window window, PhysicalKey key)
        {
            window.KeyPressQwerty(key, RawInputModifiers.Alt);
            window.KeyReleaseQwerty(key, RawInputModifiers.Alt);
            ControlTestHost.Layout(window);
        }
    }
}
