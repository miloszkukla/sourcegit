using System.Diagnostics;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class MigrationTests
    {
        [AvaloniaTest]
        [TestCase(false)]
        [TestCase(true)]
        public void WindowTemplatesRenderContentAndOverlayPopups(bool customFrame)
        {
            var target = new TextBlock { Text = "SourceGit migration smoke test" };
            var popupContent = new TextBlock { Text = "Popup content" };
            var popup = new Popup
            {
                PlacementTarget = target,
                Child = popupContent,
                ShouldUseOverlayLayer = true,
            };
            var panel = new StackPanel();
            panel.Children.Add(target);
            panel.Children.Add(popup);
            var window = CreateWindow(panel);
            window.Classes.Set("custom_window_frame", customFrame);

            try
            {
                ShowAndLayout(window);
                Assert.That(target.Bounds.Width, Is.GreaterThan(0));
                Assert.That(target.Bounds.Height, Is.GreaterThan(0));

                popup.IsOpen = true;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.That(popup.IsUsingOverlayLayer, Is.True);
                Assert.That(TopLevel.GetTopLevel(popupContent), Is.SameAs(window));
                Assert.That(popupContent.Bounds.Width, Is.GreaterThan(0));
                using var frame = window.CaptureRenderedFrame();
                Assert.That(frame, Is.Not.Null);
                Assert.That(frame!.PixelSize.Width, Is.GreaterThan(0));
                SaveScreenshot(frame, customFrame ? "window-custom.png" : "window-default.png");
            }
            finally
            {
                popup.IsOpen = false;
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase("BtnYes", true)]
        [TestCase("BtnNo", false)]
        public async Task ConfirmationDialogReturnsTheClickedChoice(string buttonName, bool expected)
        {
            var owner = CreateWindow(new TextBlock { Text = "Owner" });
            var dialog = new Views.Confirm();
            try
            {
                ShowAndLayout(owner);
                dialog.SetData("Continue migration?", Models.ConfirmButtonType.YesNo);
                var result = dialog.ShowDialog<bool>(owner);
                dialog.UpdateLayout();
                Dispatcher.UIThread.RunJobs();

                Assert.That(dialog.FindControl<TextBlock>("Message")!.Text, Is.EqualTo("Continue migration?"));
                var button = dialog.FindControl<Button>(buttonName)!;
                var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), dialog);
                Assert.That(center, Is.Not.Null);
                dialog.MouseDown(center!.Value, MouseButton.Left);
                dialog.MouseUp(center.Value, MouseButton.Left);

                Assert.That(await result.WaitAsync(TimeSpan.FromSeconds(5)), Is.EqualTo(expected));
            }
            finally
            {
                dialog.Close();
                owner.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(Key.Enter)]
        [TestCase(Key.Space)]
        public void ListActionsDoNotChangeSelectionBeforeTheParentHandlesTheKey(Key key)
        {
            var list = new Views.ListBoxEx
            {
                ItemsSource = new[] { "first", "second", "third" },
                SelectionMode = SelectionMode.Multiple,
            };
            var window = CreateWindow(list);
            try
            {
                ShowAndLayout(window);
                var second = list.ContainerFromIndex(1)!;
                Assert.That(second.Focus(), Is.True);
                list.SelectedIndex = 0;
                var parentReceivedKey = false;
                window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
                {
                    if (e.Key == key)
                        parentReceivedKey = true;
                }, RoutingStrategies.Bubble);

                window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
                window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);

                Assert.That(list.SelectedItems, Is.EquivalentTo(new[] { "first" }));
                Assert.That(parentReceivedKey, Is.True, "SourceGit's parent actions must receive Enter and Space.");
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void ListArrowNavigationAndShiftSelectionStillWork()
        {
            var list = new Views.ListBoxEx
            {
                ItemsSource = new[] { "first", "second", "third" },
                SelectionMode = SelectionMode.Multiple,
            };
            var window = CreateWindow(list);
            try
            {
                ShowAndLayout(window);
                list.SelectedIndex = 0;
                list.ContainerFromIndex(0)!.Focus();
                window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.None);
                Assert.That(list.SelectedItem, Is.EqualTo("second"));

                window.KeyPressQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Shift);
                window.KeyReleaseQwerty(PhysicalKey.ArrowDown, RawInputModifiers.Shift);
                Assert.That(list.SelectedItems, Is.EquivalentTo(new[] { "second", "third" }));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void CompiledBranchNameBindingPropagatesValidationAndRecovery()
        {
            var repository = CreateRepositoryDirectory();
            var viewModel = new ViewModels.CreateBranch(repository, new Models.Branch
            {
                Name = "main",
                FullName = "refs/heads/main",
                Head = new string('1', 40),
                IsLocal = true,
            });
            var view = new Views.CreateBranch { DataContext = viewModel };
            var window = CreateWindow(view);
            try
            {
                ShowAndLayout(window);
                var textBox = view.GetVisualDescendants().OfType<Views.BranchOrTagNameTextBox>().Single();
                Assert.That(textBox.Focus(), Is.True);
                window.KeyTextInput("invalid..name");
                Dispatcher.UIThread.RunJobs();

                Assert.That(viewModel.Name, Is.EqualTo("invalid..name"));
                Assert.That(viewModel.HasErrors, Is.True);
                Assert.That(DataValidationErrors.GetHasErrors(textBox), Is.True);

                textBox.SelectAll();
                window.KeyTextInput("feature/new branch");
                Dispatcher.UIThread.RunJobs();

                Assert.That(viewModel.Name, Is.EqualTo("feature/new-branch"));
                Assert.That(viewModel.HasErrors, Is.False);
                Assert.That(DataValidationErrors.GetHasErrors(textBox), Is.False);
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void RevisionEditorLoadsAndShapesTextWhileRemainingReadOnly()
        {
            const string text = "class Example\n{\n    string Name = \"Hello\";\n}\n";
            var editor = new Views.RevisionTextFileView
            {
                DataContext = new Models.RevisionTextFile { FileName = "Example.cs", Content = text },
            };
            var window = CreateWindow(editor);
            try
            {
                ShowAndLayout(window);
                editor.TextArea.TextView.EnsureVisualLines();
                Assert.That(editor.Text, Is.EqualTo(text));
                Assert.That(editor.TextArea.TextView.VisualLines, Is.Not.Empty);
                Assert.That(editor.TextArea.Focus(), Is.True);
                window.KeyTextInput("must not replace the revision");
                Assert.That(editor.Text, Is.EqualTo(text));

                using var frame = window.CaptureRenderedFrame();
                Assert.That(frame, Is.Not.Null);
                SaveScreenshot(frame!, "revision-editor.png");
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void DiffScrollBindingTracksTheCurrentContextInBothDirections()
        {
            var diff = new Models.TextDiff
            {
                Lines = Enumerable.Range(1, 120).Select(line => new Models.TextDiffLine
                {
                    Type = Models.TextDiffLineType.Normal,
                    Content = $"Line {line}",
                    OldLineNumber = line,
                    NewLineNumber = line,
                }).ToList(),
                MaxLineNumber = 120,
            };
            var option = new Models.DiffOption(new Models.Change { Path = "example.txt" }, true);
            var firstContext = new ViewModels.CombinedTextDiff(option, diff);
            var view = new Views.TextDiffView { DataContext = firstContext };
            var window = CreateWindow(view);
            try
            {
                ShowAndLayout(window);
                var editor = view.GetVisualDescendants().OfType<Views.CombinedTextDiffPresenter>().Single();
                var scroll = editor.GetVisualDescendants().OfType<ScrollViewer>().Single();
                firstContext.ScrollOffset = new Vector(0, 100);
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.That(scroll.Offset.Y, Is.EqualTo(100).Within(1));

                scroll.SetCurrentValue(ScrollViewer.OffsetProperty, new Vector(0, 200));
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.That(firstContext.ScrollOffset.Y, Is.EqualTo(200).Within(1));

                var nextContext = new ViewModels.CombinedTextDiff(option, diff);
                view.DataContext = nextContext;
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                editor = view.GetVisualDescendants().OfType<Views.CombinedTextDiffPresenter>().Single();
                scroll = editor.GetVisualDescendants().OfType<ScrollViewer>().Single();
                nextContext.ScrollOffset = new Vector(0, 140);
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.That(scroll.Offset.Y, Is.EqualTo(140).Within(1));

                firstContext.ScrollOffset = new Vector(0, 300);
                Dispatcher.UIThread.RunJobs();
                Assert.That(scroll.Offset.Y, Is.EqualTo(140).Within(1), "The old context must no longer drive this editor.");

                using var frame = window.CaptureRenderedFrame();
                Assert.That(frame, Is.Not.Null);
                SaveScreenshot(frame!, "diff-editor.png");
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        [TestCase(false)]
        [TestCase(true)]
        public async Task BranchDescriptionSurvivesNativeAndOverlayPopupHosts(bool overlay)
        {
            var repository = CreateRepositoryDirectory();
            await RunGit(repository.FullPath, "init", "--quiet");
            await RunGit(repository.FullPath, "config", "branch.main.description", "Migration branch description");
            var branch = new Models.Branch
            {
                Name = "main",
                FullName = "refs/heads/main",
                IsLocal = true,
                Head = new string('1', 40),
            };
            var tree = new Views.BranchTree
            {
                DataContext = repository,
                Nodes = [ViewModels.BranchTreeNode.Create("main", "refs/heads/main", branch, 0)],
            };
            var description = new Views.BranchTreeNodeDescription { DataContext = branch };
            var popup = new Popup { Child = description, ShouldUseOverlayLayer = overlay };
            var panel = new Grid();
            panel.Children.Add(tree);
            panel.Children.Add(popup);
            var window = CreateWindow(panel);
            try
            {
                ShowAndLayout(window);
                popup.PlacementTarget = tree.GetVisualDescendants().OfType<Border>()
                    .Single(border => ReferenceEquals(ToolTip.GetTip(border), branch));
                popup.IsOpen = true;
                window.UpdateLayout();

                await WaitUntil(() => description.IsVisible);

                Assert.That(description.Text, Is.EqualTo("Migration branch description"));
                Assert.That(popup.IsUsingOverlayLayer, Is.EqualTo(overlay));
            }
            finally
            {
                popup.IsOpen = false;
                window.Close();
            }
        }

        private static Views.ChromelessWindow CreateWindow(Control content)
        {
            return new Views.ChromelessWindow { Width = 800, Height = 500, Content = content };
        }

        private static void ShowAndLayout(Window window)
        {
            window.Show();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        private static ViewModels.Repository CreateRepositoryDirectory()
        {
            var path = Path.Combine(TestAppBuilder.TemporaryDirectory, Guid.NewGuid().ToString("N"));
            var gitDir = Path.Combine(path, ".git");
            Directory.CreateDirectory(gitDir);
            return new ViewModels.Repository(false, path, gitDir);
        }

        private static async Task RunGit(string directory, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo(Native.OS.GitExecutable)
            {
                WorkingDirectory = directory,
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
            };
            foreach (var argument in arguments)
                startInfo.ArgumentList.Add(argument);
            using var process = Process.Start(startInfo)!;
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            await process.WaitForExitAsync();
            Assert.That(process.ExitCode, Is.Zero, await error);
            await output;
        }

        private static async Task WaitUntil(Func<bool> condition)
        {
            var timeout = Stopwatch.StartNew();
            while (!condition() && timeout.Elapsed < TimeSpan.FromSeconds(5))
                await Task.Delay(10);
            Assert.That(condition(), Is.True, "The asynchronous UI update did not complete.");
        }

        private static void SaveScreenshot(Bitmap frame, string name)
        {
            var directory = Path.Combine(TestContext.CurrentContext.TestDirectory, "MigrationScreenshots");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, name);
            frame.Save(path, PngBitmapEncoderOptions.Default);
            TestContext.AddTestAttachment(path, "SourceGit rendered with Avalonia 12 on the headless Skia platform.");
        }
    }
}
