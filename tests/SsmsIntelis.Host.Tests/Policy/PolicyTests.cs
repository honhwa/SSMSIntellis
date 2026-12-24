using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Text;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Policy;
using Xunit;

namespace SsmsIntelis.Host.Tests.Policy
{
    public class TriggerPolicyTests
    {
        internal static CompletionContext Ctx(string textWithCaret)
        {
            int caret = textWithCaret.IndexOf('|');
            string text = textWithCaret.Remove(caret, 1);
            using (var d = new DocumentState(new StringTextSource(text)))
                return CompletionEngine.Analyze(d, caret, CompletionOptions.Default);
        }

        [Theory]
        // explicit
        [InlineData("SELECT |", TriggerKind.Explicit, ' ', false, TriggerDecision.Start)]
        [InlineData("|", TriggerKind.Explicit, ' ', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM |", TriggerKind.Explicit, ' ', true, TriggerDecision.Start)]
        [InlineData("N'ab|'", TriggerKind.Explicit, ' ', false, TriggerDecision.Start)]
        [InlineData("SET |", TriggerKind.Explicit, ' ', false, TriggerDecision.Start)]
        // typed word chars, no session
        [InlineData("SELECT a|", TriggerKind.Typed, 'a', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM t|", TriggerKind.Typed, 't', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM _|", TriggerKind.Typed, '_', false, TriggerDecision.Start)]
        [InlineData("SELECT @|", TriggerKind.Typed, '@', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM #|", TriggerKind.Typed, '#', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM [|", TriggerKind.Typed, '[', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM dbo.|", TriggerKind.Typed, '.', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM db..|", TriggerKind.Typed, '.', false, TriggerDecision.Start)]
        [InlineData("SELECT x.|", TriggerKind.Typed, '.', false, TriggerDecision.Start)]
        [InlineData("USE d|", TriggerKind.Typed, 'd', false, TriggerDecision.Start)]
        [InlineData("EXEC p|", TriggerKind.Typed, 'p', false, TriggerDecision.Start)]
        [InlineData("DECLARE @x i|", TriggerKind.Typed, 'i', false, TriggerDecision.Start)]
        [InlineData("SELECT é|", TriggerKind.Typed, 'é', false, TriggerDecision.Start)]
        // typed word chars, open session
        [InlineData("SELECT a|", TriggerKind.Typed, 'a', true, TriggerDecision.Continue)]
        [InlineData("SELECT *|", TriggerKind.Typed, '_', true, TriggerDecision.Continue)]
        [InlineData("SELECT dbo.|", TriggerKind.Typed, '.', true, TriggerDecision.Restart)]
        [InlineData("SELECT [|", TriggerKind.Typed, '[', true, TriggerDecision.Restart)]
        [InlineData("SELECT a1|", TriggerKind.Typed, '1', true, TriggerDecision.Continue)]
        // suppressed contexts (P-01)
        [InlineData("SELECT N'ab|'", TriggerKind.Typed, 'b', false, TriggerDecision.None)]
        [InlineData("N'ab|'", TriggerKind.Typed, 'b', false, TriggerDecision.None)]
        [InlineData("SELECT 'ab|'", TriggerKind.Typed, 'b', false, TriggerDecision.None)]
        [InlineData("-- x|", TriggerKind.Typed, 'x', false, TriggerDecision.None)]
        [InlineData("/* x|", TriggerKind.Typed, 'x', false, TriggerDecision.None)]
        [InlineData("$(V|", TriggerKind.Typed, 'V', false, TriggerDecision.None)]
        [InlineData("SELECT 1 -- x.|", TriggerKind.Typed, '.', false, TriggerDecision.None)]
        // digits
        [InlineData("SELECT 1|", TriggerKind.Typed, '1', false, TriggerDecision.None)]
        [InlineData("SELECT 12|", TriggerKind.Typed, '2', false, TriggerDecision.None)]
        // space, comma, paren
        [InlineData("SELECT * FROM |", TriggerKind.Typed, ' ', false, TriggerDecision.Start)]
        [InlineData("SELECT * FROM t JOIN |", TriggerKind.Typed, ' ', false, TriggerDecision.Start)]
        [InlineData("SELECT a, |", TriggerKind.Typed, ' ', false, TriggerDecision.Start)]
        [InlineData("SELECT a,|", TriggerKind.Typed, ',', false, TriggerDecision.Start)]
        [InlineData("DECLARE @x |", TriggerKind.Typed, ' ', false, TriggerDecision.Start)]
        [InlineData("SELECT 1 |", TriggerKind.Typed, ' ', false, TriggerDecision.None)]
        [InlineData("SELECT * FROM t |", TriggerKind.Typed, ' ', false, TriggerDecision.None)]
        [InlineData("SELECT * FROM t |", TriggerKind.Typed, ' ', true, TriggerDecision.Restart)]
        [InlineData("SELECT a|", TriggerKind.Typed, ',', true, TriggerDecision.Restart)]
        [InlineData("SELECT f(|", TriggerKind.Typed, '(', true, TriggerDecision.Restart)]
        [InlineData("SELECT |", TriggerKind.Typed, ' ', true, TriggerDecision.Restart)]
        // other punctuation
        [InlineData("SELECT a;|", TriggerKind.Typed, ';', true, TriggerDecision.Dismiss)]
        [InlineData("SELECT a;|", TriggerKind.Typed, ';', false, TriggerDecision.Dismiss)]
        [InlineData("SELECT a)|", TriggerKind.Typed, ')', true, TriggerDecision.Dismiss)]
        [InlineData("SELECT a=|", TriggerKind.Typed, '=', true, TriggerDecision.Dismiss)]
        [InlineData("SELECT a+|", TriggerKind.Typed, '+', false, TriggerDecision.Dismiss)]
        [InlineData("SELECT 'x|", TriggerKind.Typed, '\'', true, TriggerDecision.Dismiss)]
        [InlineData("SELECT a]|", TriggerKind.Typed, ']', true, TriggerDecision.Dismiss)]
        // backspace
        [InlineData("SELECT |", TriggerKind.Backspace, ' ', true, TriggerDecision.Continue)]
        [InlineData("SELECT a|", TriggerKind.Backspace, ' ', true, TriggerDecision.Continue)]
        [InlineData("SELECT |", TriggerKind.Backspace, ' ', false, TriggerDecision.None)]
        [InlineData("SELECT a|", TriggerKind.Backspace, ' ', false, TriggerDecision.None)]
        public void Trigger_table(string text, TriggerKind kind, char ch, bool open, TriggerDecision expected)
        {
            Assert.Equal(expected, TriggerPolicy.Decide(kind, ch, open, Ctx(text)));
        }

        // F2: which contexts open on space / ',' / '('.
        [Theory]
        [InlineData("SET |", ' ', TriggerDecision.Start)]
        [InlineData("SET NOCOUNT |", ' ', TriggerDecision.Start)]
        [InlineData("USE |", ' ', TriggerDecision.Start)]
        [InlineData("SELECT * FROM t JOIN u ON |", ' ', TriggerDecision.Start)]
        [InlineData("SELECT a FROM t GROUP BY |", ' ', TriggerDecision.Start)]
        [InlineData("INSERT INTO t (|", '(', TriggerDecision.Start)]
        [InlineData("INSERT INTO t (a, |", ' ', TriggerDecision.Start)]
        [InlineData("|", ' ', TriggerDecision.None)]
        [InlineData("SELECT 1; |", ' ', TriggerDecision.None)]
        [InlineData("SELECT * FROM t |", ' ', TriggerDecision.None)]
        [InlineData("EXEC p |", ' ', TriggerDecision.None)]
        public void Separator_start_table(string text, char ch, TriggerDecision expected)
        {
            Assert.Equal(expected, TriggerPolicy.Decide(TriggerKind.Typed, ch, false, Ctx(text)));
        }

        [Fact]
        public void Set_options_start_on_space_and_explicit()
        {
            var ctx = Ctx("SET |");
            Assert.Equal(ContextKind.Keyword, ctx.Kind);
            Assert.Equal(ClauseKind.SetStatement, ctx.Clause);
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.Decide(TriggerKind.Typed, ' ', false, ctx));
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.Decide(TriggerKind.Explicit, ' ', false, ctx));
        }

        // F1: letters at statement start must start (empty doc, after ';', and after an unterminated statement on a new line).
        [Theory]
        [InlineData("S|", 'S')]
        [InlineData("SEL|", 'L')]
        [InlineData("SELECT 1;\nS|", 'S')]
        [InlineData("SELECT * FROM t\nS|", 'S')]
        [InlineData("SELECT * FROM t\nSEL|", 'L')]
        [InlineData("SELECT a FROM t WHERE a = 1\n\nSEL|", 'L')]
        public void Letters_at_statement_start_start(string text, char ch)
        {
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.Decide(TriggerKind.Typed, ch, false, Ctx(text)));
        }

        // F3: a digit-led word never starts or keeps a session.
        [Theory]
        [InlineData('1', "1", true, TriggerDecision.Dismiss)]
        [InlineData('0', "10", true, TriggerDecision.Dismiss)]
        [InlineData('e', "1e", true, TriggerDecision.Dismiss)]
        [InlineData('1', "1", false, TriggerDecision.None)]
        [InlineData('1', "a1", true, TriggerDecision.Continue)]
        [InlineData('a', "a", true, TriggerDecision.Continue)]
        public void Numeric_word_rules(char ch, string word, bool open, TriggerDecision expected)
        {
            Assert.Equal(expected, TriggerPolicy.Decide(TriggerKind.Typed, ch, open, Ctx("SELECT x.a FROM t x WHERE x.a = " + word + "|"), typedWord: word));
        }

        [Fact]
        public void Digit_after_equals_has_no_context_to_start()
        {
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(TriggerKind.Typed, '1', false, Ctx("SELECT x.a FROM t x WHERE x.a = 1|")));
        }

        [Theory]
        [InlineData('a', true)]
        [InlineData('_', true)]
        [InlineData('@', true)]
        [InlineData('#', true)]
        [InlineData('.', true)]
        [InlineData('[', true)]
        [InlineData(' ', true)]
        [InlineData(',', true)]
        [InlineData('(', true)]
        [InlineData('1', false)]
        [InlineData(';', false)]
        [InlineData('=', false)]
        public void May_start(char ch, bool expected)
        {
            Assert.Equal(expected, TriggerPolicy.MayStart(ch));
        }

        // Restart-on-'.' (SSMS-001 note 1): the host executes Restart; the fresh session starts from the member context.
        [Fact]
        public void Dot_with_open_session_restarts_into_member_list()
        {
            Assert.Equal(TriggerDecision.Restart, TriggerPolicy.Decide(TriggerKind.Typed, '.', true, null));
            var ctx = Ctx("SELECT * FROM Sales.|");
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.Decide(TriggerKind.Typed, '.', false, ctx));
        }

        [Theory]
        [InlineData(TriggerKind.Explicit, ' ', false)]
        [InlineData(TriggerKind.Typed, 'a', false)]
        [InlineData(TriggerKind.Typed, '.', true)]
        [InlineData(TriggerKind.Typed, ';', true)]
        [InlineData(TriggerKind.Backspace, ' ', true)]
        public void Disabled_is_always_None(TriggerKind kind, char ch, bool open)
        {
            var opts = new IntelisOptions(enabled: false);
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(opts, kind, ch, open, Ctx("SELECT * FROM |")));
        }

        [Fact]
        public void Null_context_never_starts_typed()
        {
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(TriggerKind.Typed, 'a', false, null));
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(TriggerKind.Typed, ' ', false, null));
        }
    }

    public class CommitPolicyTests
    {
        private static IntelisOptions O(CommitKeys k = CommitKeys.TabAndEnter, bool space = false) => new IntelisOptions(commitKeys: k, commitOnSpace: space);

        [Theory]
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.Tab, false, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.Enter, false, "Item000", "Item", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Enter, CommitKeys.Enter, false, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Enter, CommitKeys.Tab, false, "Item000", "Item", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "Item000", "Item000", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "Item000", "item000", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.Enter, false, "ISSUE", "issue", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "Item000", "", CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, "Item000", "Item000", CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, null, "x", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, null, "x", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, false, "Item000", "Item000", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Space, CommitKeys.Tab, false, "Item000", "Item", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Space, CommitKeys.Enter, true, "Item000", "Item", CommitDecision.Commit)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, null, "", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Other, CommitKeys.TabAndEnter, false, "Item000", "Item", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Other, CommitKeys.Tab, true, "Item000", "Item", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Other, CommitKeys.Enter, false, null, null, CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, true, "Item000", "Ite", CommitDecision.Commit)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "Item000", null, CommitDecision.Commit)]
        // F3: a numeric token is never replaced
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "LOG10", "1", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, "LOG10", "10", CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, "LOG10", "1", CommitDecision.InsertAndContinue)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "a1b", "a1", CommitDecision.Commit)]
        public void Commit_table(CommitKey key, CommitKeys keys, bool space, string selected, string typed, CommitDecision expected)
        {
            Assert.Equal(expected, CommitPolicy.Decide(key, O(keys, space), selected, typed));
        }
    }

    public class OptionsTests
    {
        [Fact]
        public void Defaults()
        {
            var o = IntelisOptions.Default;
            Assert.True(o.Enabled); Assert.Equal(0, o.AutoShowDelayMs); Assert.Equal(CommitKeys.TabAndEnter, o.CommitKeys);
            Assert.False(o.CommitOnSpace); Assert.Equal(500, o.MaxItems); Assert.False(o.FileLog);
        }

        [Fact]
        public void Validate_clamps()
        {
            var o = new IntelisOptions(autoShowDelayMs: 5000, maxItems: -3, commitKeys: (CommitKeys)99).Validate();
            Assert.Equal(1000, o.AutoShowDelayMs); Assert.Equal(1, o.MaxItems); Assert.Equal(CommitKeys.TabAndEnter, o.CommitKeys);
            Assert.Equal(0, new IntelisOptions(autoShowDelayMs: -1).Validate().AutoShowDelayMs);
        }

        [Fact]
        public void Converts()
        {
            var o = new IntelisOptions(maxItems: 7, serverExclude: "prod*;dev", databaseInclude: "a,b");
            Assert.Equal(7, o.ToCompletionOptions().MaxItems);
            var f = o.ToConnectionFilter();
            Assert.False(f.IsAllowed("prod1", "a"));
            Assert.False(f.IsAllowed("x", "c"));
            Assert.True(f.IsAllowed("x", "B"));
        }
    }
}
