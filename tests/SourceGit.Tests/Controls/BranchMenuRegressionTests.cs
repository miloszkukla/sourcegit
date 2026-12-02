using System.Reflection;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class BranchMenuRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(false, TestDisplayName = "BranchTree_LocalBranchMenu_OffersOnlyAvailableHeadActions_UnbornHead", Label = "")]
        [InlineData(true, TestDisplayName = "BranchTree_LocalBranchMenu_OffersOnlyAvailableHeadActions_ExistingHead", Label = "")]
        public void BranchTree_LocalBranchMenu_OffersOnlyAvailableHeadActions(bool hasCurrentBranch)
        {
            using var directory = new TestDirectory();
            var repository = new ViewModels.Repository(false, directory.Path, directory.CreateDirectory(".git"));
            var current = new Models.Branch { Name = "current", FullName = "refs/heads/current", Head = new string('1', 40), IsLocal = true, IsCurrent = true };
            var selected = new Models.Branch { Name = "topic", FullName = "refs/heads/topic", Head = new string('2', 40), IsLocal = true };
            if (hasCurrentBranch)
                typeof(ViewModels.Repository).GetProperty(nameof(ViewModels.Repository.CurrentBranch))!.SetValue(repository, current);
            repository.Branches.Add(selected);
            var tree = new Views.BranchTree { DataContext = repository };

            var menu = Assert.IsType<ContextMenu>(typeof(Views.BranchTree)
                .GetMethod("CreateContextMenuForLocalBranch", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(tree, [repository, selected]));
            var items = menu.Items.OfType<MenuItem>().ToArray();
            Assert.Contains(items, item => Equals(item.Header, App.Text("BranchCM.Checkout", "topic")) && item.IsEnabled);
            Assert.Contains(items, item => Equals(item.Header, App.Text("BranchCM.Rename", "topic")) && item.IsEnabled);
            Assert.Contains(items, item => Equals(item.Header, App.Text("BranchCM.CompareWith")) && item.IsEnabled);
            foreach (var header in new[]
            {
                App.Text("BranchCM.Merge", "topic", "current"),
                App.Text("BranchCM.Rebase", "current", "topic"),
                App.Text("BranchCM.InteractiveRebase.Manually", "current", "topic"),
                App.Text("BranchCM.CompareWithHead"),
            })
            {
                Assert.Equal(hasCurrentBranch, items.Any(item => Equals(item.Header, header)));
            }
        }
    }
}
