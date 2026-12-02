using Avalonia.Controls;
using SourceGit.ViewModels;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Unit")]
public class LayoutInfoTests
{
    [Fact]
    public void CommitHeight_CollapsedLayoutUpdates_DoNotOverwriteExpandedHeight()
    {
        var layout = new LayoutInfo { WorkingCopyCommitHeight = new GridLength(225) };

        layout.IsWorkingCopyCommitPaneCollapsed = true;
        layout.VisibleWorkingCopyCommitHeight = new GridLength(0);

        Assert.Equal(0, layout.VisibleWorkingCopyCommitHeight.Value);
        Assert.Equal(225, layout.WorkingCopyCommitHeight.Value);
        Assert.Equal(0, layout.WorkingCopyCommitSplitterHeight.Value);
        Assert.Equal(28, layout.WorkingCopyCommitOptionsHeight.Value);

        layout.IsWorkingCopyCommitPaneCollapsed = false;

        Assert.Equal(225, layout.VisibleWorkingCopyCommitHeight.Value);
        Assert.Equal(4, layout.WorkingCopyCommitSplitterHeight.Value);
        Assert.Equal(40, layout.WorkingCopyCommitOptionsHeight.Value);
        Assert.Equal(100, layout.WorkingCopyCommitMinHeight);
    }
}
