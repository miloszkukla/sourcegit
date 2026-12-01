using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.VisualTree;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class NavigationControlTests
    {
        [AvaloniaTest]
        public void GotoLineBar_PreviewsPositiveLinesClampsMaximumAndRejectsInvalidInput()
        {
            var bar = new Views.GotoLineBar { IsVisible = false };
            var previews = new List<int>();
            bar.Preview += (_, line) => previews.Add(line);
            var window = ControlTestHost.Create(bar);
            try
            {
                ControlTestHost.Show(window);
                bar.Open(12);
                ControlTestHost.Layout(window);
                var input = bar.FindControl<TextBox>("TxtLine")!;
                Assert.That(input.IsFocused, Is.True);
                foreach (var text in new[] { "1", "12", "13", "0", "-1", "not a number", "2147483648" })
                {
                    input.SelectAll();
                    window.KeyTextInput(text);
                    ControlTestHost.Layout(window);
                }

                Assert.That(previews, Is.EqualTo(new[] { 1, 12, 12 }));
                bar.Open(7);
                ControlTestHost.Layout(window);
                Assert.That(input.Text, Is.Empty);
                window.KeyTextInput("8");
                ControlTestHost.Layout(window);
                Assert.That(previews, Is.EqualTo(new[] { 1, 12, 12, 7 }));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(Key.Enter)]
        [TestCase(Key.Escape)]
        public void GotoLineBar_EnterAndEscapeCloseAndRaiseClosed(Key key)
        {
            var bar = new Views.GotoLineBar { IsVisible = false };
            var closed = 0;
            bar.Closed += (_, _) => closed++;
            var window = ControlTestHost.Create(bar);
            try
            {
                ControlTestHost.Show(window);
                bar.Open(10);
                ControlTestHost.Layout(window);
                Assert.That(bar.IsVisible, Is.True);

                ControlTestHost.Press(window, key);

                Assert.That(bar.IsVisible, Is.False);
                Assert.That(closed, Is.EqualTo(1));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void GotoLineBar_LosingFocusClosesWithoutSubmitting()
        {
            var bar = new Views.GotoLineBar { IsVisible = false };
            var button = new Button { Content = "Elsewhere" };
            var panel = new StackPanel();
            panel.Children.Add(bar);
            panel.Children.Add(button);
            var closed = 0;
            bar.Closed += (_, _) => closed++;
            var window = ControlTestHost.Create(panel);
            try
            {
                ControlTestHost.Show(window);
                bar.Open(10);
                ControlTestHost.Layout(window);
                Assert.That(bar.FindControl<TextBox>("TxtLine")!.IsFocused, Is.True);

                Assert.That(button.Focus(), Is.True);
                ControlTestHost.Layout(window);

                Assert.That(bar.IsVisible, Is.False);
                Assert.That(closed, Is.Zero);
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void DiffView_GotoLineTargetsNewSideAndClosesAfterContextReplacement()
        {
            var diff = new Models.TextDiff
            {
                MaxLineNumber = 23,
                Lines =
                [
                    new() { Type = Models.TextDiffLineType.Indicator, Content = "@@ -10,3 +20,4 @@" },
                    new() { Type = Models.TextDiffLineType.Normal, Content = "before", OldLineNumber = 10, NewLineNumber = 20 },
                    new() { Type = Models.TextDiffLineType.Deleted, Content = "removed", OldLineNumber = 11 },
                    new() { Type = Models.TextDiffLineType.Added, Content = "inserted one", NewLineNumber = 21 },
                    new() { Type = Models.TextDiffLineType.Added, Content = "inserted two", NewLineNumber = 22 },
                    new() { Type = Models.TextDiffLineType.Normal, Content = "after", OldLineNumber = 12, NewLineNumber = 23 },
                ],
            };
            var option = new Models.DiffOption(new Models.Change { Path = "example.txt" }, true);
            var view = new Views.TextDiffView { DataContext = new ViewModels.TwoSideTextDiff(option, diff) };
            var window = ControlTestHost.Create(view);
            try
            {
                ControlTestHost.Show(window);
                var presenters = view.GetVisualDescendants().OfType<Views.SingleSideTextDiffPresenter>().ToArray();
                var oldSide = presenters.Single(x => x.IsOld);
                var newSide = presenters.Single(x => !x.IsOld);
                oldSide.TextArea.Caret.Line = 2;
                view.ShowGotoLine();
                ControlTestHost.Layout(window);
                var bar = view.FindControl<Views.GotoLineBar>("GotoLineBar")!;
                Assert.That(bar.IsVisible, Is.True);
                window.KeyTextInput("22");
                ControlTestHost.Layout(window);

                Assert.That(newSide.TextArea.Caret.Line, Is.EqualTo(4));
                Assert.That(oldSide.TextArea.Caret.Line, Is.EqualTo(2));
                Assert.That(newSide.GetMaxNewLineNumber(), Is.EqualTo(23));

                view.DataContext = new ViewModels.CombinedTextDiff(option, diff);
                ControlTestHost.Layout(window);
                Assert.That(bar.IsVisible, Is.False);
                view.ShowGotoLine();
                ControlTestHost.Layout(window);
                window.KeyTextInput("22");
                ControlTestHost.Layout(window);
                var combined = view.GetVisualDescendants().OfType<Views.CombinedTextDiffPresenter>().Single();
                Assert.That(combined.TextArea.Caret.Line, Is.EqualTo(5), "Combined mode includes the deleted row before new line 22.");
                ControlTestHost.Press(window, Key.Escape);
                Assert.That(bar.IsVisible, Is.False);
                Assert.That(combined.TextArea.IsFocused, Is.True);

                view.DataContext = new ViewModels.CombinedTextDiff(option, new Models.TextDiff());
                ControlTestHost.Layout(window);
                view.ShowGotoLine();
                Assert.That(bar.IsVisible, Is.False);
            }
            finally
            {
                window.Close();
            }
        }
    }
}
