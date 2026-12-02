using SourceGit.Models;
using Xunit;

namespace SourceGit.Tests;

[Trait("Category", "Unit")]
public class FilteredCommitGraphTests
{
    [Fact]
    public void ProjectsThroughHiddenLinearAndMergeCommits_WithoutChangingParents()
    {
        var root = new Commit { SHA = "root" };
        var left = new Commit { SHA = "left", Parents = [root.SHA] };
        var right = new Commit { SHA = "right", Parents = [root.SHA] };
        var merge = new Commit { SHA = "merge", Parents = [left.SHA, right.SHA] };
        var middle = new Commit { SHA = "middle", Parents = [merge.SHA] };
        var after = new Commit { SHA = "after", Parents = [middle.SHA] };
        List<Commit> loaded = [after, middle, merge, left, right, root];
        List<Commit> visible = [after, left, right, root];

        var parents = FilteredCommitGraph.GetParents(loaded, visible, null!, false);

        Assert.Equal(new[] { left.SHA, right.SHA }, parents[after.SHA]);
        Assert.Equal(new[] { root.SHA }, parents[left.SHA]);
        Assert.Equal(new[] { root.SHA }, parents[right.SHA]);
        Assert.Empty(parents[root.SHA]);
        Assert.Equal(new[] { middle.SHA }, after.Parents);
        Assert.Equal(new[] { left.SHA, right.SHA }, merge.Parents);

        var firstParents = FilteredCommitGraph.GetParents(loaded, visible, null!, true);
        Assert.Equal(new[] { left.SHA }, firstParents[after.SHA]);
    }

    [Fact]
    public void CombinesMergeProjectionAndColumnFilters_DeduplicatesSharedAncestors()
    {
        var root = new Commit { SHA = "root" };
        var left = new Commit { SHA = "left", Parents = [root.SHA] };
        var right = new Commit { SHA = "right", Parents = [root.SHA] };
        var after = new Commit { SHA = "after", Parents = ["hidden-merge"] };
        List<Commit> loaded = [after, left, right, root];
        List<Commit> visible = [after, root];
        var mergeProjection = new Dictionary<string, List<string>> { [after.SHA] = [left.SHA, right.SHA] };

        var parents = FilteredCommitGraph.GetParents(loaded, visible, mergeProjection, false);

        Assert.Equal(new[] { root.SHA }, parents[after.SHA]);
        Assert.Equal(new[] { "hidden-merge" }, after.Parents);
    }

    [Fact]
    public void RemovesProjectedParentsReachableThroughOtherVisibleParents()
    {
        var root = new Commit { SHA = "root", Parents = ["boundary"] };
        var left = new Commit { SHA = "left", Parents = [root.SHA] };
        var right = new Commit { SHA = "right", Parents = [root.SHA] };
        var hiddenMerge = new Commit { SHA = "hidden", Parents = [left.SHA, right.SHA, root.SHA, "boundary", "other-boundary"] };
        var after = new Commit { SHA = "after", Parents = [hiddenMerge.SHA] };
        List<Commit> loaded = [after, hiddenMerge, left, right, root];
        List<Commit> visible = [root, after, right, left];

        var parents = FilteredCommitGraph.GetParents(loaded, visible, null!, false);

        Assert.Equal(new[] { left.SHA, right.SHA, "other-boundary" }, parents[after.SHA]);
        Assert.Equal(new[] { root.SHA }, parents[left.SHA]);
        Assert.Equal(new[] { root.SHA }, parents[right.SHA]);
        Assert.Equal(new[] { "boundary" }, parents[root.SHA]);
    }

    [Fact]
    public void PreservesUnloadedBoundary_AndReturnsEmptyForHiddenRoot()
    {
        var hiddenRoot = new Commit { SHA = "root" };
        var withRoot = new Commit { SHA = "with-root", Parents = [hiddenRoot.SHA] };
        var withBoundary = new Commit { SHA = "with-boundary", Parents = ["outside-loaded-history"] };

        var parents = FilteredCommitGraph.GetParents([withRoot, withBoundary, hiddenRoot], [withRoot, withBoundary], null!, false);

        Assert.Empty(parents[withRoot.SHA]);
        Assert.Equal(new[] { "outside-loaded-history" }, parents[withBoundary.SHA]);
        Assert.Empty(FilteredCommitGraph.GetParents([withRoot], [], null!, false));
    }

    [Fact]
    public void ProjectsLongHiddenChainWithoutRecursiveStackGrowth()
    {
        var commits = new List<Commit>();
        for (var i = 0; i < 20000; i++)
        {
            var commit = new Commit { SHA = i.ToString() };
            if (i > 0)
                commit.Parents.Add((i - 1).ToString());
            commits.Add(commit);
        }

        var parents = FilteredCommitGraph.GetParents(commits, [commits[^1], commits[0]], null!, false);

        Assert.Equal(new[] { commits[0].SHA }, parents[commits[^1].SHA]);
    }
}
