using Avalonia.Controls;
using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class BranchSelectionRegressionTests
    {
        [AvaloniaTheory]
        [InlineData("a", TestDisplayName = "BranchTree_Select_RevealsExactBranch_SingleCharacter", Label = "")]
        [InlineData("feature/a", TestDisplayName = "BranchTree_Select_RevealsExactBranch_GroupedSingleCharacter", Label = "")]
        [InlineData("feature/sub/a", TestDisplayName = "BranchTree_Select_RevealsExactBranch_NestedSingleCharacter", Label = "")]
        [InlineData("feature/topic", TestDisplayName = "BranchTree_Select_RevealsExactBranch_LongerName", Label = "")]
        public void BranchTree_Select_RevealsExactBranch(string name)
        {
            var branch = new Models.Branch { Name = name, FullName = "refs/heads/" + name, IsLocal = true };
            var other = new Models.Branch { Name = "unrelated", FullName = "refs/heads/unrelated", IsLocal = true };
            var builder = new ViewModels.BranchTreeNode.Builder(Models.BranchSortMode.Name, Models.BranchSortMode.Name);
            builder.Run([branch, other], [], false);
            var tree = new Views.BranchTree { Nodes = builder.Locals };
            var window = ControlTestHost.Create(tree);
            try
            {
                ControlTestHost.Show(window);

                tree.Select(branch);
                ControlTestHost.Layout(window);

                var list = tree.FindControl<ListBox>("BranchesPresenter")!;
                var selected = Assert.IsType<ViewModels.BranchTreeNode>(list.SelectedItem);
                Assert.Same(branch, selected.Backend);
                Assert.Contains(selected, tree.Rows);
                Assert.All(tree.Rows.Where(node => !node.IsBranch), node => Assert.True(node.IsExpanded));
            }
            finally
            {
                window.Close();
            }
        }
    }
}
