using Avalonia;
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
    public class CommitMessageControlTests
    {
        [AvaloniaTest]
        [TestCase("", 0, 5, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_Empty")]
        [TestCase(" \r\n\t", 0, 5, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_Whitespace")]
        [TestCase("Alpha   ", 5, 5, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_TrailingWhitespace")]
        [TestCase("Alpha\nBeta\n\nbody ignored", 10, 10, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_MultilineParagraph")]
        [TestCase(" \r\nAlpha \r\nBeta\t\r\n \r\nignored", 10, 10, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_Crlf")]
        [TestCase("1234", 4, 5, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_BelowLimit")]
        [TestCase("12345", 5, 5, false, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_AtLimit")]
        [TestCase("123456", 6, 5, true, TestName = "CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide_AboveLimit")]
        public void CommitMessage_SubjectUsesFirstParagraphAndWarnsOnlyAboveGuide(string text, int length, int guide, bool warn)
        {
            var editor = new Views.CommitMessageTextBox { SubjectGuideLength = guide, Text = text };

            Assert.That(editor.SubjectLength, Is.EqualTo(length));
            Assert.That(editor.WarnSubjectLength, Is.EqualTo(warn));
            if (length > 0)
            {
                editor.SubjectGuideLength = length - 1;
                Assert.That(editor.WarnSubjectLength, Is.True);
                editor.SubjectGuideLength = length;
                Assert.That(editor.WarnSubjectLength, Is.False);
                editor.Text = string.Empty;
                Assert.That(editor.SubjectLength, Is.Zero);
                Assert.That(editor.WarnSubjectLength, Is.False);
            }
        }

        [AvaloniaTest]
        [TestCase(Key.Tab)]
        [TestCase(Key.Enter)]
        public void CommitMessage_TrailerCompletionReplacesOnlyBodyPrefixAndMovesCaret(Key acceptKey)
        {
            var editor = new Views.CommitMessageTextBox { SubjectGuideLength = 72 };
            var window = ControlTestHost.Create(editor);
            try
            {
                ControlTestHost.Show(window);
                Assert.That(editor.Focus(), Is.True);
                editor.Text = "Subject\n\n";
                editor.CaretIndex = editor.Text.Length;
                window.KeyTextInput("S");
                ControlTestHost.Layout(window);
                Assert.That(editor.Suggestions, Is.Null, "A single letter is below the trailer suggestion threshold.");
                window.KeyTextInput("i");
                ControlTestHost.Layout(window);
                Assert.That(editor.Suggestions.Select(x => x.Text), Is.EqualTo(new[] { "Signed-off-by: " }));

                ControlTestHost.Press(window, acceptKey);

                Assert.That(editor.Text, Is.EqualTo("Subject\n\nSigned-off-by: "));
                Assert.That(editor.CaretIndex, Is.EqualTo(24));
                Assert.That(editor.Suggestions, Is.Null);

                editor.Text = "Si";
                editor.CaretIndex = editor.Text.Length;
                Assert.That(editor.Suggestions, Is.Null, "A subject prefix is not a trailer.");
                editor.Text = "Subject\n\nAlready Si";
                editor.CaretIndex = editor.Text.Length;
                Assert.That(editor.Suggestions, Is.Null, "A word inside a body line is not a trailer prefix.");
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void CommitMessage_TrailerKeysWrapAndEscapeClearsWithoutChangingText()
        {
            var editor = new Views.CommitMessageTextBox();
            var window = ControlTestHost.Create(editor);
            try
            {
                ControlTestHost.Show(window);
                Assert.That(editor.Focus(), Is.True);
                editor.Text = "Subject\n\n";
                editor.CaretIndex = editor.Text.Length;
                window.KeyTextInput("Re");
                ControlTestHost.Layout(window);
                Assert.That(editor.Suggestions.Select(x => x.Text), Is.EqualTo(new[] { "Reference-to: ", "Refs: ", "Reviewed-by: " }));
                Assert.That(editor.SelectedSuggestionIndex, Is.Zero);

                ControlTestHost.Press(window, Key.Up);
                Assert.That(editor.SelectedSuggestionIndex, Is.EqualTo(2));
                ControlTestHost.Press(window, Key.Down);
                Assert.That(editor.SelectedSuggestionIndex, Is.Zero);
                ControlTestHost.Press(window, Key.Down);
                Assert.That(editor.SelectedSuggestionIndex, Is.EqualTo(1));
                ControlTestHost.Press(window, Key.Escape);
                Assert.That(editor.Suggestions, Is.Null);
                Assert.That(editor.Text, Is.EqualTo("Subject\n\nRe"));
            }
            finally
            {
                window.Close();
            }
        }

        [AvaloniaTest]
        public void CommitMessage_SuggestionPreservesSuffixAndIgnoresStaleRange()
        {
            var editor = new TextBox { Text = "left<old>right", CaretIndex = 0 };
            var suggestion = new Views.CommitMessageTextBoxSuggestion(editor, "replacement", 5, 3);

            suggestion.Use();

            Assert.That(editor.Text, Is.EqualTo("left<replacement>right"));
            Assert.That(editor.CaretIndex, Is.EqualTo(16));
            new Views.CommitMessageTextBoxSuggestion(editor, "ignored", 100, 2).Use();
            Assert.That(editor.Text, Is.EqualTo("left<replacement>right"));
            Assert.That(editor.CaretIndex, Is.EqualTo(16));
        }

        [AvaloniaTest]
        [TestCase(true, TestName = "CommitMessageEditor_BuiltinSaveAppliesMessageAndCancelLeavesCallerUntouched_Save")]
        [TestCase(false, TestName = "CommitMessageEditor_BuiltinSaveAppliesMessageAndCancelLeavesCallerUntouched_Cancel")]
        public void CommitMessageEditor_BuiltinSaveAppliesMessageAndCancelLeavesCallerUntouched(bool save)
        {
            var applied = new List<string>();
            var window = new Views.CommitMessageEditor();
            window.AsBuiltin("custom-types.json", "initial summary", applied.Add);
            var closed = false;
            window.Closed += (_, _) => closed = true;
            try
            {
                ControlTestHost.Show(window);
                var editor = window.GetVisualDescendants().OfType<Views.CommitMessageTextBox>().Single();
                Assert.That(editor.Text, Is.EqualTo("initial summary"));
                Assert.That(window.ConventionalTypesOverride, Is.EqualTo("custom-types.json"));
                Assert.That(editor.Focus(), Is.True);
                editor.SelectAll();
                window.KeyTextInput("updated summary\n\nbody");
                ControlTestHost.Layout(window);
                Assert.That(window.FindControl<Views.CommitMessageToolBox>("Editor")!.CommitMessage, Is.EqualTo("updated summary\n\nbody"));

                var button = window.GetVisualDescendants().OfType<Button>().Single(x => save ? x.Classes.Contains("primary") : x.HotKey?.Key == Key.Escape);
                var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window);
                Assert.That(point, Is.Not.Null);
                window.MouseDown(point!.Value, MouseButton.Left);
                window.MouseUp(point.Value, MouseButton.Left);

                Assert.That(closed, Is.True);
                Assert.That(applied, Is.EqualTo(save ? new[] { "updated summary\n\nbody" } : Array.Empty<string>()));
            }
            finally
            {
                window.Close();
            }
        }
    }
}
