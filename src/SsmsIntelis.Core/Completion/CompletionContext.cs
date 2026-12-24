using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>What the analyzer concluded about the caret position.</summary>
    public sealed class CompletionContext
    {
        private static readonly string[] NoNames = new string[0];
        private static readonly Keyword[] NoKeywords = new Keyword[0];

        /// <summary>The "no completion" context.</summary>
        public static CompletionContext None { get; } = new CompletionContext(new Builder());

        internal CompletionContext(Builder b)
        {
            Kind = b.Kind;
            Allowed = b.Allowed;
            Clause = b.Clause;
            ReplaceSpan = b.ReplaceSpan;
            Filter = b.Filter;
            FilterIsBracketed = b.FilterIsBracketed;
            Qualifier = b.Qualifier;
            TargetObject = b.TargetObject;
            UsedNames = b.UsedNames;
            AllowedKeywords = b.AllowedKeywords;
            StatementFirstToken = b.StatementFirstToken;
            StatementLastToken = b.StatementLastToken;
            CaretTokenIndex = b.CaretTokenIndex;
            DatePartFunction = b.DatePartFunction;
        }

        /// <summary>When <see cref="Allowed"/> has DateParts: the function whose datepart argument this is (see DateParts); else 0.</summary>
        internal int DatePartFunction { get; }

        /// <summary>Context kind.</summary>
        public ContextKind Kind { get; }

        /// <summary>Allowed candidate categories.</summary>
        public CandidateKinds Allowed { get; }

        /// <summary>Clause the caret is in.</summary>
        public ClauseKind Clause { get; }

        /// <summary>Text the chosen item replaces (current word including '[' or '@').</summary>
        public TextSpan ReplaceSpan { get; }

        /// <summary>Typed text from word start to caret, without '['; "" if none.</summary>
        public string Filter { get; }

        /// <summary>True when the typed word started with '['.</summary>
        public bool FilterIsBracketed { get; }

        /// <summary>Parts before the trailing '.', or null.</summary>
        public MultiPartName? Qualifier { get; }

        /// <summary>ExecArgs procedure, InsertColumns table, JoinOn right-hand source name; else null.</summary>
        public MultiPartName? TargetObject { get; }

        /// <summary>Names already used (ExecArgs parameters, InsertColumns columns); else empty.</summary>
        public IReadOnlyList<string> UsedNames { get; }

        /// <summary>Keywords offered when <see cref="Allowed"/> has Keywords.</summary>
        public IReadOnlyList<Keyword> AllowedKeywords { get; }

        /// <summary>Index of the statement's first token (-1 when unknown).</summary>
        public int StatementFirstToken { get; }

        /// <summary>Index of the statement's last token (-1 when unknown).</summary>
        public int StatementLastToken { get; }

        /// <summary>Index of the token at or before the caret (-1 when none).</summary>
        public int CaretTokenIndex { get; }

        /// <summary>Mutable builder used by the analyzer.</summary>
        internal sealed class Builder
        {
            public ContextKind Kind;
            public CandidateKinds Allowed;
            public ClauseKind Clause;
            public TextSpan ReplaceSpan;
            public string Filter = string.Empty;
            public bool FilterIsBracketed;
            public MultiPartName? Qualifier;
            public MultiPartName? TargetObject;
            public IReadOnlyList<string> UsedNames = NoNames;
            public IReadOnlyList<Keyword> AllowedKeywords = NoKeywords;
            public int StatementFirstToken = -1;
            public int StatementLastToken = -1;
            public int CaretTokenIndex = -1;
            public int DatePartFunction;

            public CompletionContext Build() => new CompletionContext(this);
        }
    }
}
