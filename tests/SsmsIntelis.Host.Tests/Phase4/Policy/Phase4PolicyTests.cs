using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Policy;
using SsmsIntelis.Host.Tests.Policy;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Policy
{
    public class Phase4TriggerPolicyTests
    {
        [Theory]
        [InlineData("SELECT *|", false, TriggerDecision.Start)]
        [InlineData("SELECT *|", true, TriggerDecision.Start)]
        [InlineData("SELECT DISTINCT *|", false, TriggerDecision.Start)]
        [InlineData("SELECT TOP 5 *|", false, TriggerDecision.Start)]
        [InlineData("SELECT a, *|", false, TriggerDecision.Start)]
        [InlineData("SELECT x.*|", false, TriggerDecision.Start)]
        [InlineData("SELECT COUNT(*|", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT COUNT(*|", true, TriggerDecision.Dismiss)]
        [InlineData("SELECT 2 *|", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT a *|", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT * FROM t WHERE a *|", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT 1 /*|", false, TriggerDecision.Dismiss)]
        [InlineData("-- *|", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT '*|'", false, TriggerDecision.Dismiss)]
        [InlineData("SELECT * FROM t GROUP BY a *|", true, TriggerDecision.Dismiss)]
        public void Typed_star_rule(string text, bool sessionOpen, TriggerDecision expected)
        {
            CompletionContext c = TriggerPolicyTests.Ctx(text);
            Assert.Equal(expected, TriggerPolicy.Decide(TriggerKind.Typed, '*', sessionOpen, c));
        }

        [Fact]
        public void Typed_star_without_context_dismisses()
        {
            Assert.Equal(TriggerDecision.Dismiss, TriggerPolicy.Decide(TriggerKind.Typed, '*', false, null));
        }

        [Fact]
        public void Typed_star_when_disabled_is_none()
        {
            CompletionContext c = TriggerPolicyTests.Ctx("SELECT *|");
            Assert.Equal(TriggerDecision.None, TriggerPolicy.Decide(TriggerKind.Typed, '*', false, c, enabled: false));
        }

        [Fact]
        public void MayStart_includes_star()
        {
            Assert.True(TriggerPolicy.MayStart('*'));
            Assert.False(TriggerPolicy.MayStart('+'));
        }

        [Theory]
        [InlineData("SELECT * FROM |", TriggerDecision.Start)]
        [InlineData("SELECT a FROM t WHERE |", TriggerDecision.Start)]
        [InlineData("SELECT * FROM t JOIN |", TriggerDecision.Start)]
        [InlineData("SELECT * FROM t WHERE x.|", TriggerDecision.Start)]
        [InlineData("SELECT * FROM dbo.|", TriggerDecision.Start)]
        [InlineData("EXEC |", TriggerDecision.Start)]
        [InlineData("DECLARE @x |", TriggerDecision.Start)]
        [InlineData("USE |", TriggerDecision.Start)]
        [InlineData("SELECT |", TriggerDecision.Start)]
        [InlineData("SELECT * FROM t |", TriggerDecision.None)]
        [InlineData("|", TriggerDecision.None)]
        [InlineData("SET |", TriggerDecision.None)]
        [InlineData("-- x |", TriggerDecision.None)]
        [InlineData("SELECT 'x |'", TriggerDecision.None)]
        [InlineData("GRANT |", TriggerDecision.None)]
        [InlineData("SELECT * FROM t ORDER |", TriggerDecision.None)]
        public void DecideAfterCommit_table(string text, TriggerDecision expected)
        {
            CompletionContext c = TriggerPolicyTests.Ctx(text);
            TriggerDecision d = TriggerPolicy.DecideAfterCommit(c);
            // ObjectRef/ColumnRef/Member/ExecTarget/DataType/Database start; keyword-only and None contexts never do.
            if (expected == TriggerDecision.Start) Assert.Equal(TriggerDecision.Start, d);
            else Assert.Equal(TriggerDecision.None, d);
        }

        [Fact]
        public void DecideAfterCommit_snippet_ssf_ends_in_object_ref()
        {
            CompletionContext c = TriggerPolicyTests.Ctx("SELECT * FROM |");
            Assert.Equal(ContextKind.ObjectRef, c.Kind);
            Assert.Equal(TriggerDecision.Start, TriggerPolicy.DecideAfterCommit(c));
        }

        [Fact]
        public void DecideAfterCommit_null_or_disabled_is_none()
        {
            CompletionContext c = TriggerPolicyTests.Ctx("SELECT * FROM |");
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(null));
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(c, enabled: false));
        }

        [Fact]
        public void DecideAfterCommit_keyword_only_context_is_none()
        {
            CompletionContext c = TriggerPolicyTests.Ctx("SELECT * FROM t |");
            Assert.Equal(ContextKind.Keyword, c.Kind);
            Assert.Equal(TriggerDecision.None, TriggerPolicy.DecideAfterCommit(c));
        }
    }

    public class Phase4CommitPolicyTests
    {
        private static IntelisOptions O(CommitKeys k = CommitKeys.TabAndEnter, bool space = false) => new IntelisOptions(commitKeys: k, commitOnSpace: space);

        [Theory]
        // key, keys option, space option, selected, typed, tabOnly, expected
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, "x", "", true, CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.Tab, false, "x", "", true, CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.Enter, false, "x", "", true, CommitDecision.Commit)]
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, true, "x", "", true, CommitDecision.Commit)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "x", "", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.Enter, false, "x", "", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.Tab, false, "x", "", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, true, "x", "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, false, "x", "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, "x", "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.Tab, true, "x", "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Other, CommitKeys.TabAndEnter, false, "x", "s", true, CommitDecision.InsertAndContinue)]
        // not tab-only: unchanged
        [InlineData(CommitKey.Tab, CommitKeys.Enter, false, "x", "", false, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, "x", "", false, CommitDecision.Commit)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, "x", "s", false, CommitDecision.Commit)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, false, "x", "s", false, CommitDecision.InsertAndContinue)]
        // no selection: nothing commits whatever the flag says
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, null, "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Enter, CommitKeys.TabAndEnter, false, null, "s", true, CommitDecision.DismissAndPassThrough)]
        [InlineData(CommitKey.Space, CommitKeys.TabAndEnter, true, null, "s", true, CommitDecision.InsertAndContinue)]
        // a number being typed never commits, even Tab on a tab-only row
        [InlineData(CommitKey.Tab, CommitKeys.TabAndEnter, false, "x", "12", true, CommitDecision.DismissAndPassThrough)]
        public void Tab_only_table(CommitKey key, CommitKeys keys, bool space, string selected, string typed, bool tabOnly, CommitDecision expected)
        {
            Assert.Equal(expected, CommitPolicy.Decide(key, O(keys, space), selected, typed, tabOnly));
        }

        [Fact]
        public void Default_argument_keeps_old_behaviour()
        {
            Assert.Equal(CommitDecision.Commit, CommitPolicy.Decide(CommitKey.Enter, O(), "x", ""));
        }
    }
}
