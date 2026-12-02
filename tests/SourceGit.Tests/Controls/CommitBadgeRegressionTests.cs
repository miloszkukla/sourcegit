using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class CommitBadgeRegressionTests
    {
        [AvaloniaTheory]
        [InlineData(false, TestDisplayName = "CommitRefs_HitTesting_MatchesRenderedRectangles_SingleRow", Label = "")]
        [InlineData(true, TestDisplayName = "CommitRefs_HitTesting_MatchesRenderedRectangles_WrappedRows", Label = "")]
        public void CommitRefs_HitTesting_MatchesRenderedRectangles(bool wrap)
        {
            var decorators = new[]
            {
                new Models.Decorator { Name = "first", Type = Models.DecoratorType.LocalBranchHead },
                new Models.Decorator { Name = "second", Type = Models.DecoratorType.LocalBranchHead },
                new Models.Decorator { Name = "third", Type = Models.DecoratorType.Tag },
            };
            var presenter = new Views.CommitRefsPresenter
            {
                DataContext = new Models.Commit { Decorators = [.. decorators] },
                FontSize = 12,
                AllowWrap = wrap,
                Width = wrap ? 100 : 500,
                Height = 80,
            };
            var window = ControlTestHost.Create(presenter);
            try
            {
                ControlTestHost.Show(window);
                var drawing = new DrawingGroup();
                using (var context = drawing.Open())
                    presenter.Render(context);
                // The renderer's outlined rectangles are the independent geometry oracle.
                var bounds = drawing.Children.OfType<GeometryDrawing>()
                    .Where(item => item.Pen != null && item.Geometry is { } geometry && geometry.Bounds.Width > 16 && geometry.Bounds.Height == 16)
                    .Select(item => item.Geometry!.Bounds).ToArray();
                Assert.Equal(3, bounds.Length);
                Assert.Equal(wrap, bounds[1].Y > bounds[0].Y);
                for (var index = 0; index < bounds.Length; index++)
                {
                    Assert.Same(decorators[index], presenter.DecoratorAt(bounds[index].Center));
                    Assert.Same(decorators[index], presenter.DecoratorAt(new Point(bounds[index].Right - 1, bounds[index].Center.Y)));
                }

                var gap = wrap
                    ? new Point(bounds[0].Center.X, (bounds[0].Bottom + bounds[1].Y) / 2)
                    : new Point((bounds[0].Right + bounds[1].X) / 2, bounds[0].Center.Y);
                Assert.Null(presenter.DecoratorAt(gap));
                Assert.Null(presenter.DecoratorAt(new Point(bounds[0].X - 1, bounds[0].Center.Y)));
                Assert.Null(presenter.DecoratorAt(new Point(bounds[0].Center.X, bounds[0].Y - 1)));
                Assert.Null(presenter.DecoratorAt(new Point(bounds[^1].Right + 1, bounds[^1].Center.Y)));
            }
            finally
            {
                window.Close();
            }
        }
    }
}
