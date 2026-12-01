using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

using NUnit.Framework;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    public class InputInteractionTests
    {
        [AvaloniaTest]
        public async Task BranchName_PasteNormalizesWhitespaceAndPreservesUnicode()
        {
            var textBox = new Views.BranchOrTagNameTextBox();
            var window = ControlTestHost.Create(textBox);
            try
            {
                ControlTestHost.Show(window);
                Assert.That(textBox.Focus(), Is.True);
                var clipboard = window.Clipboard;
                Assert.That(clipboard, Is.Not.Null);

                await Views.ControlExtensions.CopyTextAsync(textBox, "feature/Avalonia 12\t迁移");
                Assert.That(await clipboard!.TryGetTextAsync(), Is.EqualTo("feature/Avalonia 12\t迁移"));

                textBox.Paste();
                await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
                ControlTestHost.Layout(window);

                Assert.That(textBox.Text, Is.EqualTo("feature/Avalonia-12-迁移"));
            }
            finally
            {
                try
                {
                    if (window.Clipboard is { } clipboard)
                        await clipboard.ClearAsync();
                }
                finally
                {
                    window.Close();
                }
            }
        }

        [AvaloniaTest]
        [TestCase(true, TestName = "Welcome_DragOverDistinguishesRepositoryPayloadFromPlainText_RepositoryPayload")]
        [TestCase(false, TestName = "Welcome_DragOverDistinguishesRepositoryPayloadFromPlainText_OrdinaryTextPayload")]
        public void Welcome_DragOverDistinguishesRepositoryPayloadFromPlainText(bool repositoryPayload)
        {
            using var state = new TestPreferencesScope();
            var checkRepositoryStatus = state.Preferences.CheckRepositoryStatusOnWelcome;
            var welcome = new Views.Welcome { DataContext = ViewModels.Welcome.Instance };
            var window = ControlTestHost.Create(welcome);
            window.Width = 1000;
            window.Height = 600;
            try
            {
                state.Preferences.CheckRepositoryStatusOnWelcome = false;
                ControlTestHost.Show(window);
                var target = welcome.FindControl<ListBox>("TreeContainer");
                Assert.That(target, Is.Not.Null);
                Assert.That(target!.Bounds.Width, Is.GreaterThan(20));
                Assert.That(target.Bounds.Height, Is.GreaterThan(20));
                var point = target.TranslatePoint(new Point(10, 10), window);
                Assert.That(point, Is.Not.Null);

                using var data = new DataTransfer();
                var format = repositoryPayload
                    ? DataFormat.CreateStringApplicationFormat("sourcegit-dnd-repo-node")
                    : DataFormat.Text;
                data.Add(DataTransferItem.Create(format, "test-repository"));
                DragDropEffects? observedEffect = null;
                bool? observedHandled = null;
                window.AddHandler(DragDrop.DragOverEvent, (_, args) =>
                {
                    observedEffect = args.DragEffects;
                    observedHandled = args.Handled;
                }, RoutingStrategies.Bubble, handledEventsToo: true);

                try
                {
                    window.DragDrop(point!.Value, RawDragEventType.DragEnter, data, DragDropEffects.Move);
                    observedEffect = null;
                    observedHandled = null;
                    window.DragDrop(point.Value, RawDragEventType.DragOver, data, DragDropEffects.Move);

                    Assert.That(observedEffect, Is.EqualTo(repositoryPayload ? DragDropEffects.Move : DragDropEffects.None));
                    Assert.That(observedHandled, Is.True);
                }
                finally
                {
                    window.DragDrop(point!.Value, RawDragEventType.DragLeave, data, DragDropEffects.None);
                }
            }
            finally
            {
                try
                {
                    window.Close();
                }
                finally
                {
                    // Restore before the scope restores repository nodes, avoiding status commands.
                    state.Preferences.CheckRepositoryStatusOnWelcome = checkRepositoryStatus;
                }
            }
        }

        [AvaloniaTest]
        [TestCase(PhysicalKey.Enter, RawInputModifiers.None, TestName = "ListBox_ActionKeysPreserveMultipleSelectionAndBubble_Enter")]
        [TestCase(PhysicalKey.Space, RawInputModifiers.None, TestName = "ListBox_ActionKeysPreserveMultipleSelectionAndBubble_Space")]
        [TestCase(PhysicalKey.Space, RawInputModifiers.Control, TestName = "ListBox_ActionKeysPreserveMultipleSelectionAndBubble_ControlSpace")]
        public void ListBox_ActionKeysPreserveMultipleSelectionAndBubble(PhysicalKey key, RawInputModifiers modifiers)
        {
            var list = new Views.ListBoxEx
            {
                ItemsSource = new[] { "first", "second", "third" },
                SelectionMode = SelectionMode.Multiple,
            };
            var window = ControlTestHost.Create(list);
            try
            {
                ControlTestHost.Show(window);
                list.Selection.Select(0);
                list.Selection.Select(1);
                var second = list.ContainerFromIndex(1);
                Assert.That(second, Is.Not.Null);
                Assert.That(second!.Focus(), Is.True);
                Assert.That(list.SelectedItems, Is.EquivalentTo(new[] { "first", "second" }));
                var expectedKey = key == PhysicalKey.Enter ? Key.Enter : Key.Space;
                var expectedModifiers = modifiers == RawInputModifiers.Control ? KeyModifiers.Control : KeyModifiers.None;
                var parentReceivedKey = 0;
                window.AddHandler(InputElement.KeyDownEvent, (_, args) =>
                {
                    if (args.Key == expectedKey && args.KeyModifiers == expectedModifiers)
                        parentReceivedKey++;
                }, RoutingStrategies.Bubble);

                window.KeyPressQwerty(key, modifiers);
                window.KeyReleaseQwerty(key, modifiers);

                Assert.That(list.SelectedItems, Is.EquivalentTo(new[] { "first", "second" }));
                Assert.That(parentReceivedKey, Is.EqualTo(1), "SourceGit's parent actions must receive the key without changing the existing multiselection.");
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void CommitMessageEditor_FocusedSaveButtonSavesOnSpace()
        {
            var applied = new List<string>();
            var window = new Views.CommitMessageEditor();
            window.AsBuiltin(string.Empty, "feat: migrate", applied.Add);
            var closed = false;
            window.Closed += (_, _) => closed = true;
            try
            {
                ControlTestHost.Show(window);
                var editor = window.GetVisualDescendants().OfType<Views.CommitMessageTextBox>().Single();
                Assert.That(editor.Text, Is.EqualTo("feat: migrate"));
                Assert.That(editor.Focus(), Is.True);
                editor.CaretIndex = editor.Text!.Length;
                window.KeyTextInput(" to Avalonia 12");
                Assert.That(editor.Text, Is.EqualTo("feat: migrate to Avalonia 12"));
                var save = window.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("primary"));
                Assert.That(save.Focus(), Is.True);
                Assert.That(save.IsFocused, Is.True);
                Assert.That(applied, Is.Empty);
                Assert.That(closed, Is.False);

                window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

                Assert.That(applied, Is.EqualTo(new[] { "feat: migrate to Avalonia 12" }));
                Assert.That(closed, Is.True);
                Assert.That(window.IsVisible, Is.False);
            }
            finally
            {
                window.Close();
            }
        }
    }
}
