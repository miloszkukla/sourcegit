using NUnit.Framework;

using SourceGit.Models;

namespace SourceGit.Tests
{
    [TestFixture]
    public class TemplateEngineTests
    {
        [Test]
        public void Eval_KnownVariablesAndUnknownVariable_ExpandsContextInOrder()
        {
            var engine = new TemplateEngine();

            var result = engine.Eval("${branch_name}|${files_num}|${files}|${pure_files}|${unknown}", Branch(), Changes());

            Assert.That(result, Is.EqualTo("feature/ticket-42|3|src/a.cs, docs/b.md, README|a.cs, b.md, README|"));
        }

        [TestCase("${files:0}", " and 3 other files")]
        [TestCase("${files:1}", "src/a.cs and 2 other files")]
        [TestCase("${files:3}", "src/a.cs, docs/b.md, README")]
        [TestCase("${files:4}", "src/a.cs, docs/b.md, README")]
        [TestCase("${pure_files:0}", " and 3 other files")]
        [TestCase("${pure_files:1}", "a.cs and 2 other files")]
        [TestCase("${pure_files:3}", "a.cs, b.md, README")]
        [TestCase("${pure_files:4}", "a.cs, b.md, README")]
        [TestCase("${branch_name:1}", "")]
        public void Eval_FileSlices_HandlesZeroInteriorExactAndOversizedLimits(string template, string expected)
        {
            Assert.That(new TemplateEngine().Eval(template, Branch(), Changes()), Is.EqualTo(expected));
        }

        [Test]
        public void Eval_EmptyChanges_ProducesZeroCountAndEmptyLists()
        {
            var result = new TemplateEngine().Eval("${files_num}|${files}|${pure_files}|${files:2}|${pure_files:0}", Branch(), []);

            Assert.That(result, Is.EqualTo("0||||"));
        }

        [Test]
        public void Eval_EscapedDollarBackslashAndOrdinaryBackslash_PreservesLiteralText()
        {
            var result = new TemplateEngine().Eval("\\${branch_name}|\\\\|\\path", Branch(), Changes());

            Assert.That(result, Is.EqualTo("${branch_name}|\\|\\path"));
        }

        [TestCase("${branch_name/[a-z]+/X}", "X/X-42")]
        [TestCase("${branch_name/TICKET/issue}", "feature/issue-42")]
        [TestCase("${branch_name/^feature\\//}", "ticket-42")]
        [TestCase("${branch_name/ticket/issue\\}}", "feature/issue}-42")]
        [TestCase("${branch_name/(ticket)-(\\d+)/$2:$1}", "feature/42:ticket")]
        [TestCase("${branch_name/^feature\\/(ticket)-(\\d+)/issue\\}-$2}", "issue}-42")]
        [TestCase("${unknown/.+/replacement}", "")]
        public void Eval_RegexVariables_HandlesCaseCapturesAndEscapedDelimiters(string template, string expected)
        {
            Assert.That(new TemplateEngine().Eval(template, Branch(), Changes()), Is.EqualTo(expected));
        }

        [TestCase("${}")]
        [TestCase("${files:x}")]
        [TestCase("${files:-1}")]
        [TestCase("${branch_name")]
        [TestCase("${branch_name/[/replacement}")]
        [TestCase("$bare")]
        public void Eval_MalformedTokens_PreservesInput(string template)
        {
            Assert.That(new TemplateEngine().Eval(template, Branch(), Changes()), Is.EqualTo(template));
        }

        [Test]
        public void Eval_RegexPatternOrReplacementWithNewline_PreservesMalformedToken()
        {
            var engine = new TemplateEngine();

            Assert.Multiple(() =>
            {
                Assert.That(engine.Eval("${branch_name/ticket\n/replacement}", Branch(), Changes()), Is.EqualTo("${branch_name/ticket\n/replacement}"));
                Assert.That(engine.Eval("${branch_name/ticket/replacement\n}", Branch(), Changes()), Is.EqualTo("${branch_name/ticket/replacement\n}"));
            });
        }

        [Test]
        public void Eval_ReusedEngine_ResetsPriorTokens()
        {
            var engine = new TemplateEngine();

            Assert.That(engine.Eval("${branch_name}: ${files:1}", Branch(), Changes()), Is.EqualTo("feature/ticket-42: src/a.cs and 2 other files"));
            Assert.That(engine.Eval("second", Branch(), []), Is.EqualTo("second"));
        }

        private static Branch Branch() => new() { Name = "feature/ticket-42" };

        private static List<Change> Changes() =>
        [
            new() { Path = "src/a.cs" },
            new() { Path = "docs/b.md" },
            new() { Path = "README" },
        ];
    }
}
