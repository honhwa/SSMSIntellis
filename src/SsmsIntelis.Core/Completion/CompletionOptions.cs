using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Snippets;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Per-request options.</summary>
    public sealed class CompletionOptions
    {
        /// <summary>Rank items against the typed filter (default true).</summary>
        public bool Ranked { get; set; } = true;

        /// <summary>Maximum number of items returned (default 500).</summary>
        public int MaxItems { get; set; } = 500;

        /// <summary>
        /// Keep plain substring matches of filters shorter than <see cref="Matching.Matcher.MinSubstringFilter"/>
        /// (default false). Hosts that refilter a list while the user types set it, keep the extra rows as a hidden
        /// pool and show only <see cref="Matching.Matcher.RankScore"/> matches (SSMS-002 G3: "d" then "dge" → EdgeTypes).
        /// </summary>
        public bool KeepShortSubstrings { get; set; }

        /// <summary>Receives exceptions swallowed by the facade (E5).</summary>
        public Action<Exception>? ErrorSink { get; set; }

        /// <summary>Alias generation options.</summary>
        public AliasOptions Alias { get; set; } = new AliasOptions();

        /// <summary>When expanded or suggested columns carry their alias (default WhenAmbiguous).</summary>
        public ColumnQualification QualifyColumns { get; set; } = ColumnQualification.WhenAmbiguous;

        /// <summary>Append "()" to inserted functions (default true).</summary>
        public bool AddFunctionParentheses { get; set; } = true;

        /// <summary>Expand "*" to a column list (default true).</summary>
        public bool ExpandStar { get; set; } = true;

        /// <summary>Expand INSERT column and VALUES lists (default true).</summary>
        public bool ExpandInsert { get; set; } = true;

        /// <summary>Include identity columns in INSERT expansion (default false).</summary>
        public bool InsertIncludeIdentity { get; set; }

        /// <summary>Expand EXEC with its parameters (default true).</summary>
        public bool ExpandExec { get; set; } = true;

        /// <summary>Join-condition sources (default all).</summary>
        public JoinRules JoinConditions { get; set; } = JoinRules.All;

        /// <summary>Offer names from other databases (default true).</summary>
        public bool CrossDatabase { get; set; } = true;

        /// <summary>Snippets offered at keyword positions (default none).</summary>
        public SnippetCatalog Snippets { get; set; } = SnippetCatalog.Empty;

        /// <summary>Resolves snippet variables "DATE", "TIME", "USER", "MACHINE", "DBNAME"; null means an empty value.</summary>
        public Func<string, string>? SnippetVariable { get; set; }

        /// <summary>
        /// "Most picked first" usage levels; null (default) switches the feature off and the ranking is the plain one.
        /// Set it to an instance even while nothing was picked yet, so that items carry their usage identity
        /// (<see cref="CompletionItem.TryGetUsage"/>).
        /// </summary>
        public IUsageScores? Usage { get; set; }

        /// <summary>A copy that a request can read while the caller keeps editing the original.</summary>
        public CompletionOptions Clone()
        {
            var o = (CompletionOptions)MemberwiseClone();
            o.Alias = Alias?.Clone() ?? new AliasOptions();
            return o;
        }

        /// <summary>A fresh options instance with default values.</summary>
        public static CompletionOptions Default => new CompletionOptions();
    }

    /// <summary>When columns are prefixed with their alias.</summary>
    public enum ColumnQualification : byte
    {
        /// <summary>Never.</summary>
        Never,
        /// <summary>Only when the name exists in more than one source.</summary>
        WhenAmbiguous,
        /// <summary>Always.</summary>
        Always,
    }

    /// <summary>Sources of join conditions.</summary>
    [Flags]
    public enum JoinRules : byte
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>Foreign keys.</summary>
        ForeignKeys = 1,
        /// <summary>Same-named primary key column.</summary>
        SameNamePk = 2,
        /// <summary>Name pattern (for example OrderId to Orders.Id).</summary>
        NamePattern = 4,
        /// <summary>All sources.</summary>
        All = 7,
    }

    /// <summary>Letter case of generated aliases.</summary>
    public enum AliasCase
    {
        /// <summary>Lower case (default).</summary>
        Lower = 0,
        /// <summary>Upper case.</summary>
        Upper = 1,
    }

    /// <summary>Alias generation options.</summary>
    public sealed class AliasOptions
    {
        private static readonly string[] DefaultPrefixes = { "tbl", "vw" };
        private static readonly Dictionary<string, string> NoCustom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Generate aliases (default true).</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>Insert "AS" before the alias (default false).</summary>
        public bool IncludeAs { get; set; }

        /// <summary>Name prefixes ignored when building an alias (default "tbl", "vw").</summary>
        public IReadOnlyList<string> IgnorePrefixes { get; set; } = DefaultPrefixes;

        /// <summary>Fixed aliases keyed by "schema.name" or "name" (default empty).</summary>
        public IReadOnlyDictionary<string, string> Custom { get; set; } = NoCustom;

        /// <summary>Letter case of generated aliases; Custom aliases are used as typed (default Lower).</summary>
        public AliasCase Case { get; set; } = AliasCase.Lower;

        /// <summary>Start the alias with the schema's first letter (Approved.Item → ai); not for dbo or when there is no schema (default true).</summary>
        public bool SchemaPrefix { get; set; } = true;

        internal AliasOptions Clone()
        {
            return new AliasOptions
            {
                Case = Case,
                SchemaPrefix = SchemaPrefix,
                Enabled = Enabled,
                IncludeAs = IncludeAs,
                IgnorePrefixes = IgnorePrefixes,
                Custom = Custom,
            };
        }
    }
}
