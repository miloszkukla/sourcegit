using System.Globalization;
using System.Text;
using System.Text.Json;

using Avalonia.Data.Converters;
using Avalonia.Styling;

using NUnit.Framework;

using SourceGit.Converters;

using StringConverters = SourceGit.Converters.StringConverters;

namespace SourceGit.Tests
{
    [TestFixture]
    [NonParallelizable]
    [SetCulture("en-US")]
    public class ConverterTests
    {
        [Test]
        public void DateTimeConverter_RoundTrip_UsesFixedUtcWireFormat()
        {
            var options = new JsonSerializerOptions();
            options.Converters.Add(new DateTimeConverter());
            var instant = new DateTime(2024, 2, 29, 12, 34, 56, DateTimeKind.Utc);

            var json = JsonSerializer.Serialize(instant, options);
            var loaded = JsonSerializer.Deserialize<DateTime>(json, options);

            Assert.Multiple(() =>
            {
                Assert.That(json, Is.EqualTo("\"2024-02-29T12:34:56Z\""));
                Assert.That(loaded.Kind, Is.EqualTo(DateTimeKind.Local));
                Assert.That(loaded.ToUniversalTime(), Is.EqualTo(instant));
            });
        }

        [Test]
        public void DateTimeConverter_AlternateWireFormat_RejectsInput()
        {
            Assert.Throws<FormatException>(() => ReadDateTime("\"2024-02-29T12:34:56+00:00\""));
        }

        [TestCase(0L, "0 B")]
        [TestCase(1023L, "1,023 B")]
        [TestCase(1024L, "1 KB (1,024)")]
        [TestCase(1025L, "1 KB (1,025)")]
        [TestCase(1536L, "1.5 KB (1,536)")]
        [TestCase(1048575L, "1.02E+03 KB (1,048,575)")]
        [TestCase(1048576L, "1 MB (1,048,576)")]
        [TestCase(1048577L, "1 MB (1,048,577)")]
        [TestCase(1073741823L, "1.02E+03 MB (1,073,741,823)")]
        [TestCase(1073741824L, "1 GB (1,073,741,824)")]
        [TestCase(1073741825L, "1 GB (1,073,741,825)")]
        public void ToFileSize_UnitBoundaries_FormatsBytesAndScaledSize(long value, string expected)
        {
            Assert.That(Convert(LongConverters.ToFileSize, value), Is.EqualTo(expected));
        }

        [TestCase(null, "")]
        [TestCase("", "")]
        [TestCase("123456789", "123456789")]
        [TestCase("1234567890", "1234567890")]
        [TestCase("12345678901", "1234567890")]
        public void ToShortSha_LengthBoundaries_TruncatesOnlyLongHashes(string? value, string expected)
        {
            Assert.That(Convert(StringConverters.ToShortSHA, value), Is.EqualTo(expected));
        }

        [TestCase(null, "")]
        [TestCase("refs/heads/main", "main")]
        [TestCase("refs/remotes/origin/main", "origin/main")]
        [TestCase("refs/tags/v1", "refs/tags/v1")]
        [TestCase("prefix/refs/heads/main", "prefix/refs/heads/main")]
        public void TrimRefsPrefix_KnownAndUnknownReferences_RemovesOnlySupportedLeadingPrefixes(string? value, string expected)
        {
            Assert.That(Convert(StringConverters.TrimRefsPrefix, value), Is.EqualTo(expected));
        }

        [Test]
        public void ToWindowTitle_MissingValues_UsesApplicationFallbacks()
        {
            Assert.Multiple(() =>
            {
                Assert.That(StringConverters.ToWindowTitle.Convert([], typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("SourceGit"));
                Assert.That(StringConverters.ToWindowTitle.Convert(["only"], typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("SourceGit"));
                Assert.That(StringConverters.ToWindowTitle.Convert([null!, ""], typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("Repositories - Unnamed"));
                Assert.That(StringConverters.ToWindowTitle.Convert(["Work", "Team"], typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("Work - Team"));
                Assert.That(StringConverters.ToWindowTitle.Convert(["Work", null!], typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("Work - Unnamed"));
            });
        }

        [Test]
        public void ToTheme_KnownNamesAndFallbacks_ConvertsBothDirections()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Convert(StringConverters.ToTheme, "lIgHt"), Is.SameAs(ThemeVariant.Light));
                Assert.That(Convert(StringConverters.ToTheme, "DARK"), Is.SameAs(ThemeVariant.Dark));
                Assert.That(Convert(StringConverters.ToTheme, null), Is.SameAs(ThemeVariant.Default));
                Assert.That(Convert(StringConverters.ToTheme, "unknown"), Is.SameAs(ThemeVariant.Default));
                Assert.That(StringConverters.ToTheme.ConvertBack(ThemeVariant.Light, typeof(string), null!, CultureInfo.InvariantCulture), Is.EqualTo("Light"));
                Assert.That(StringConverters.ToTheme.ConvertBack(new object(), typeof(string), null!, CultureInfo.InvariantCulture), Is.Null);
            });
        }

        [TestCase(998, "998")]
        [TestCase(999, "999")]
        [TestCase(1000, "999+")]
        public void ToBadgeWithLimit_AtAndBeyondCapacity_Uses999Plus(int value, string expected)
        {
            Assert.That(Convert(IntConverters.ToBadgeWithLimit, value), Is.EqualTo(expected));
        }

        [Test]
        public void StringExtensions_QuotedArguments_EscapesQuotesWithoutChangingBackslashes()
        {
            const string input = "path\\with \"quotes\"";

            Assert.Multiple(() =>
            {
                Assert.That(input.Escaped(), Is.EqualTo("path\\with \\\"quotes\\\""));
                Assert.That(input.Quoted(), Is.EqualTo("\"path\\with \\\"quotes\\\"\""));
                Assert.That("".Quoted(), Is.EqualTo("\"\""));
            });
        }

        [Test]
        public void StringExtensions_BreMetacharacters_EscapesOnlyBasicRegexOperators()
        {
            Assert.Multiple(() =>
            {
                Assert.That(@"\.[*^${+?()}".EscapeForBRE(), Is.EqualTo(@"\\\.\[\*\^\$\{+?()}"));
                Assert.That("".EscapeForBRE(), Is.Empty);
            });
        }

        private static object? Convert(IValueConverter converter, object? value) =>
            converter.Convert(value!, typeof(string), null!, CultureInfo.InvariantCulture);

        private static DateTime ReadDateTime(string json)
        {
            var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(json));
            reader.Read();
            return new DateTimeConverter().Read(ref reader, typeof(DateTime), new JsonSerializerOptions());
        }
    }
}
