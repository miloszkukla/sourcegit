using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class ApplicationRenderingControlTests
    {
        [AvaloniaTest]
        [TestCase("Light", "#FFFFFFFF", TestName = "Welcome_Theme_RendersLocalizedSearchAndEmbeddedFonts_Light")]
        [TestCase("Dark", "#FF1C1C1C", TestName = "Welcome_Theme_RendersLocalizedSearchAndEmbeddedFonts_Dark")]
        public void Welcome_Theme_RendersLocalizedSearchAndEmbeddedFonts(string themeName, string contentsColor)
        {
            using var state = new TestPreferencesScope();
            var app = (App)Application.Current!;
            var previousTheme = app.RequestedThemeVariant;
            var previousStatusChecks = state.Preferences.CheckRepositoryStatusOnWelcome;
            var theme = themeName == "Light" ? ThemeVariant.Light : ThemeVariant.Dark;
            var welcome = new Views.Welcome { DataContext = ViewModels.Welcome.Instance };
            var window = CreateWindow(welcome);
            try
            {
                state.Preferences.CheckRepositoryStatusOnWelcome = false;
                app.RequestedThemeVariant = theme;
                ControlTestHost.Show(window);
                AssertRendered(window);

                Assert.That(welcome.ActualThemeVariant, Is.EqualTo(theme));
                Assert.That(app.TryGetResource("Brush.Contents", theme, out var contentsBrush), Is.True);
                Assert.That(contentsBrush, Is.InstanceOf<ISolidColorBrush>());
                Assert.That(((ISolidColorBrush)contentsBrush!).Color, Is.EqualTo(Color.Parse(contentsColor)));

                var search = welcome.FindControl<TextBox>("SearchBox");
                Assert.That(search, Is.Not.Null);
                Assert.That(search!.Bounds.Width, Is.GreaterThan(0));
                Assert.That(search.Bounds.Height, Is.GreaterThan(0));
                Assert.That(search.Background, Is.InstanceOf<ISolidColorBrush>());
                Assert.That(((ISolidColorBrush)search.Background!).Color, Is.EqualTo(Color.Parse(contentsColor)));
                Assert.That(search.PlaceholderText, Is.EqualTo(LocalizedText("Welcome.Search")));

                AssertEmbeddedFont(app, theme, "Fonts.Default", "Inter");
                AssertEmbeddedFont(app, theme, "Fonts.Monospace", "JetBrains Mono NL");
            }
            finally
            {
                try
                {
                    window.Close();
                }
                finally
                {
                    app.RequestedThemeVariant = previousTheme;
                    // Restoring this flag can start status checks. Keep the scoped
                    // repository list empty until after the flag has been restored.
                    state.Preferences.CheckRepositoryStatusOnWelcome = previousStatusChecks;
                }
            }
        }

        [AvaloniaTest]
        [TestCase(Models.ConfirmButtonType.YesNo, "Yes", "No", TestName = "Confirmation_ButtonMode_RendersLocalizedLabelsAndCaptionButtons_YesNo")]
        [TestCase(Models.ConfirmButtonType.OkCancel, "Sure", "Cancel", TestName = "Confirmation_ButtonMode_RendersLocalizedLabelsAndCaptionButtons_OkCancel")]
        public void Confirmation_ButtonMode_RendersLocalizedLabelsAndCaptionButtons(Models.ConfirmButtonType buttonMode, string acceptKey, string cancelKey)
        {
            var window = new Views.Confirm();
            try
            {
                window.SetData("Keep the migration changes?", buttonMode);
                ControlTestHost.Show(window);
                AssertRendered(window);

                var accept = window.FindControl<Button>("BtnYes");
                var cancel = window.FindControl<Button>("BtnNo");
                Assert.That(accept, Is.Not.Null);
                Assert.That(cancel, Is.Not.Null);
                Assert.That(accept!.Content, Is.EqualTo(LocalizedText(acceptKey)));
                Assert.That(cancel!.Content, Is.EqualTo(LocalizedText(cancelKey)));

                var captions = window.GetVisualDescendants().OfType<Views.CaptionButtons>().ToArray();
                Assert.That(captions, Has.Length.EqualTo(1));
                Assert.That(captions[0].IsCloseButtonOnly, Is.True);
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(false, TestName = "TextDiffView_Layout_RendersExactDocumentsAndVisualLines_Combined")]
        [TestCase(true, TestName = "TextDiffView_Layout_RendersExactDocumentsAndVisualLines_Split")]
        public void TextDiffView_Layout_RendersExactDocumentsAndVisualLines(bool split)
        {
            var view = new Views.TextDiffView { DataContext = CreateDiffContext(split) };
            var window = CreateWindow(view);
            try
            {
                ControlTestHost.Show(window);
                AssertRendered(window);

                var presenters = view.GetVisualDescendants().OfType<Views.ThemedTextDiffPresenter>().ToArray();
                Assert.That(presenters, Has.Length.EqualTo(split ? 2 : 1));
                foreach (var presenter in presenters)
                {
                    Assert.That(presenter.TextArea.TextView.VisualLinesValid, Is.True);
                    Assert.That(presenter.TextArea.TextView.VisualLines, Is.Not.Empty);
                }

                var contextText = string.Concat(Enumerable.Range(3, 80).Select(line => $"// Context line {line}\n"));
                if (split)
                {
                    var sides = presenters.OfType<Views.SingleSideTextDiffPresenter>().ToArray();
                    Assert.That(sides, Has.Length.EqualTo(2));
                    Assert.That(sides.Count(presenter => presenter.IsOld), Is.EqualTo(1));
                    Assert.That(sides.Single(presenter => presenter.IsOld).Text,
                        Is.EqualTo("@@ -1,82 +1,82 @@\n// Example\nvar version = 11;\n" + contextText));
                    Assert.That(sides.Single(presenter => !presenter.IsOld).Text,
                        Is.EqualTo("@@ -1,82 +1,82 @@\n// Example\nvar version = 12;\n" + contextText));
                }
                else
                {
                    Assert.That(presenters[0], Is.TypeOf<Views.CombinedTextDiffPresenter>());
                    Assert.That(presenters[0].Text,
                        Is.EqualTo("@@ -1,82 +1,82 @@\n// Example\nvar version = 11;\nvar version = 12;\n" + contextText));
                }
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void CombinedDiff_MouseWheel_UpdatesContextOffset()
        {
            var context = CreateDiffContext(false);
            var view = new Views.TextDiffView { DataContext = context };
            var window = CreateWindow(view);
            try
            {
                ControlTestHost.Show(window);
                AssertRendered(window);
                var presenter = view.GetVisualDescendants().OfType<Views.CombinedTextDiffPresenter>().Single();
                Assert.That(context.ScrollOffset.Y, Is.Zero);
                Assert.That(presenter.VerticalOffset, Is.Zero);

                ScrollWithWheel(window, presenter);

                Assert.That(context.ScrollOffset.Y, Is.GreaterThan(0));
                Assert.That(presenter.VerticalOffset, Is.EqualTo(context.ScrollOffset.Y).Within(1));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(true, TestName = "SplitDiff_MouseWheelFromEitherSide_SynchronizesEditorsAndSharedOffset_Old")]
        [TestCase(false, TestName = "SplitDiff_MouseWheelFromEitherSide_SynchronizesEditorsAndSharedOffset_New")]
        public void SplitDiff_MouseWheelFromEitherSide_SynchronizesEditorsAndSharedOffset(bool scrollOldSide)
        {
            var context = CreateDiffContext(true);
            var view = new Views.TextDiffView { DataContext = context };
            var window = CreateWindow(view);
            try
            {
                ControlTestHost.Show(window);
                AssertRendered(window);
                var presenters = view.GetVisualDescendants().OfType<Views.SingleSideTextDiffPresenter>().ToArray();
                Assert.That(presenters, Has.Length.EqualTo(2));
                Assert.That(context.ScrollOffset.Y, Is.Zero);
                foreach (var presenter in presenters)
                    Assert.That(presenter.VerticalOffset, Is.Zero);

                ScrollWithWheel(window, presenters.Single(presenter => presenter.IsOld == scrollOldSide));

                Assert.That(context.ScrollOffset.Y, Is.GreaterThan(0));
                foreach (var presenter in presenters)
                    Assert.That(presenter.VerticalOffset, Is.EqualTo(context.ScrollOffset.Y).Within(1));

                context.ScrollOffset = new Vector(0, 240);
                AssertRendered(window);

                Assert.That(context.ScrollOffset.Y, Is.EqualTo(240));
                foreach (var presenter in presenters)
                    Assert.That(presenter.VerticalOffset, Is.EqualTo(240).Within(1));
            }
            finally
            {
                window.Close();
            }
        }

        private static Window CreateWindow(Control content) => new() { Width = 1000, Height = 600, Content = content };

        private static string LocalizedText(string key)
        {
            var text = App.Text(key);
            Assert.That(text, Is.Not.Empty);
            Assert.That(text, Is.Not.EqualTo($"Text.{key}"));
            return text;
        }

        private static void AssertEmbeddedFont(App app, ThemeVariant theme, string resourceKey, string familyName)
        {
            Assert.That(app.TryGetResource(resourceKey, theme, out var resource), Is.True);
            Assert.That(resource, Is.TypeOf<FontFamily>());
            var glyphTypeface = new Typeface((FontFamily)resource!).GlyphTypeface;
            Assert.That(glyphTypeface.FamilyName, Is.EqualTo(familyName));
            Assert.That(glyphTypeface.GlyphCount, Is.GreaterThan(0));
            Assert.That(glyphTypeface.CharacterToGlyphMap.TryGetGlyph('A', out var glyph), Is.True);
            Assert.That(glyph, Is.GreaterThan(0));
        }

        private static ViewModels.TextDiffContext CreateDiffContext(bool split)
        {
            var option = new Models.DiffOption(new Models.Change { Path = "Example.cs" }, true);
            var diff = new Models.TextDiff
            {
                MaxLineNumber = 82,
                AddedLines = 1,
                DeletedLines = 1,
                Lines =
                [
                    new() { Type = Models.TextDiffLineType.Indicator, Content = "@@ -1,82 +1,82 @@" },
                    new() { Type = Models.TextDiffLineType.Normal, Content = "// Example", OldLineNumber = 1, NewLineNumber = 1 },
                    new() { Type = Models.TextDiffLineType.Deleted, Content = "var version = 11;", OldLineNumber = 2, Highlights = [new(14, 2)] },
                    new() { Type = Models.TextDiffLineType.Added, Content = "var version = 12;", NewLineNumber = 2, Highlights = [new(14, 2)] },
                ],
            };
            for (var line = 3; line <= 82; line++)
            {
                diff.Lines.Add(new Models.TextDiffLine
                {
                    Type = Models.TextDiffLineType.Normal,
                    Content = $"// Context line {line}",
                    OldLineNumber = line,
                    NewLineNumber = line,
                });
            }

            return split
                ? new ViewModels.TwoSideTextDiff(option, diff)
                : new ViewModels.CombinedTextDiff(option, diff);
        }

        private static void ScrollWithWheel(Window window, Views.ThemedTextDiffPresenter presenter)
        {
            var point = presenter.TextArea.TextView.TranslatePoint(new Point(40, 40), window);
            Assert.That(point, Is.Not.Null);
            window.MouseMove(point!.Value);
            window.MouseWheel(point.Value, new Vector(0, -5));
            AssertRendered(window);
        }

        private static void AssertRendered(Window window)
        {
            ControlTestHost.Layout(window);
            using var frame = window.CaptureRenderedFrame();
            Assert.That(frame, Is.Not.Null);
            Assert.That(frame!.PixelSize.Width, Is.GreaterThan(0));
            Assert.That(frame.PixelSize.Height, Is.GreaterThan(0));
        }
    }
}
