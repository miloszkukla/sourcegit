using Avalonia.Headless.XUnit;
using Avalonia.Media;

using Xunit;

namespace SourceGit.Tests
{
    [Trait("Category", "Headless")]
    public class CommandLogRangeRegressionTests
    {
        [AvaloniaTheory]
        [InlineData("", "! [rejected]", "", TestDisplayName = "CommandLog_ErrorMarker_ColorsExactRange_AtStart", Label = "")]
        [InlineData("fatal: repository '/missing/long-prefix/", "! [rejected]", "' does not exist", TestDisplayName = "CommandLog_ErrorMarker_ColorsExactRange_LateRejected", Label = "")]
        [InlineData("", "! [remote rejected]", " trailing detail", TestDisplayName = "CommandLog_ErrorMarker_ColorsExactRange_RemoteAtStart", Label = "")]
        [InlineData("some ordinary output before ", "! [remote rejected]", "", TestDisplayName = "CommandLog_ErrorMarker_ColorsExactRange_LateRemoteAtEnd", Label = "")]
        public void CommandLog_ErrorMarker_ColorsExactRange(string prefix, string marker, string suffix)
        {
            var presenter = new Views.CommandLogContentPresenter();
            var window = ControlTestHost.Create(presenter);
            try
            {
                ControlTestHost.Show(window);
                // Isolate the application colorizer from asynchronously loaded TextMate grammars.
                presenter.TextArea.TextView.LineTransformers.Clear();
                presenter.TextArea.TextView.LineTransformers.Add(new Views.CommandLogContentPresenter.LineStyleTransformer());
                presenter.Log = "ordinary first line\n" + prefix + marker + suffix;
                ControlTestHost.Layout(window);

                var line = presenter.TextArea.TextView.GetOrConstructVisualLine(presenter.Document.GetLineByNumber(2));
                var red = line.Elements.Where(element =>
                    element.TextRunProperties.ForegroundBrush is ISolidColorBrush brush && brush.Color == Colors.Red).ToArray();

                Assert.NotEmpty(red);
                Assert.Equal(prefix.Length, red[0].RelativeTextOffset);
                Assert.Equal(prefix.Length + marker.Length, red[^1].RelativeTextOffset + red[^1].DocumentLength);
                Assert.Equal(marker, string.Concat(red.Select(element => presenter.Document.GetText(
                    line.FirstDocumentLine.Offset + element.RelativeTextOffset, element.DocumentLength))));
                Assert.All(red, element => Assert.Equal(FontWeight.Bold, element.TextRunProperties.Typeface.Weight));
            }
            finally
            {
                window.Close();
            }
        }
    }
}
