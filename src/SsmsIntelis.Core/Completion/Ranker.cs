using System;
using System.Buffers;
using System.Collections.Generic;
using SsmsIntelis.Core.Matching;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>A candidate before top-K selection. Holds references to existing strings only, so creating one does not allocate.</summary>
    internal struct Candidate
    {
        /// <summary>Display text.</summary>
        public string Name;

        /// <summary>Detail text (schema for objects, type for columns); may be null.</summary>
        public string? Detail;

        /// <summary>Insert text for <see cref="CandidateFlags.Raw"/> candidates; null means the name.</summary>
        public string? Insert;

        /// <summary>Final score (match + context weight + bonus).</summary>
        public int Score;

        /// <summary>Item kind.</summary>
        public CompletionItemKind Kind;

        /// <summary>See <see cref="CandidateFlags"/>.</summary>
        public byte Flags;

        /// <summary>Usage level included in <see cref="Score"/> (0 when unused or usage is off).</summary>
        public byte UsageLevel;

        /// <summary>Usage identity of a counted candidate (see <see cref="UsageOwner"/>); null for cached objects of the current database.</summary>
        public UsageOwner? Owner;
    }

    /// <summary>
    /// Where a usage-counted candidate lives: the database (cross-database objects have their own owner) and, for a column, its table.
    /// Shared by all candidates of one table, so a list item adds one reference only.
    /// </summary>
    internal sealed class UsageOwner
    {
        public readonly string Database;
        public readonly string? Schema;
        public readonly string? Table;

        public UsageOwner(string database, string? schema = null, string? table = null)
        {
            Database = database;
            Schema = schema;
            Table = table;
        }
    }

    /// <summary>Insert-text behavior of a candidate.</summary>
    internal static class CandidateFlags
    {
        /// <summary>Insert <see cref="Candidate.Insert"/> (or the name) as is: keywords, functions, variables, join conditions.</summary>
        public const byte Raw = 1;

        /// <summary>Prefix the schema (Detail) when it is not the default schema.</summary>
        public const byte Qualify = 2;

        /// <summary>Always prefix the schema (Detail): user-defined scalar and aggregate functions.</summary>
        public const byte AlwaysQualify = 4;

        /// <summary>The schema for <see cref="Qualify"/> is <see cref="Candidate.Insert"/> (Detail holds other text, for example a trigger's parent).</summary>
        public const byte SchemaInInsert = 8;

        /// <summary>An unqualified visible column: <see cref="Candidate.Insert"/> holds the first source's exposed name (E2), or null when it has none.</summary>
        public const byte ColumnQualifier = 16;

        /// <summary>The column name exists in more than one visible source (E2 WhenAmbiguous).</summary>
        public const byte Collapsed = 32;

        /// <summary>Only Tab commits (E4 star expansion).</summary>
        public const byte TabOnly = 64;

        /// <summary>The candidate is a catalog object or column that "most picked first" counts (see <see cref="IUsageScores"/>).</summary>
        public const byte Usage = 128;
    }

    /// <summary>Builds an item with an expansion (alias, qualified column, parentheses, ...) for a top-K candidate (CORE-011).</summary>
    internal interface IItemExpander
    {
        /// <summary>Returns the expanded item, or null to keep the plain item built from <paramref name="insert"/>.</summary>
        /// <param name="c">The candidate.</param>
        /// <param name="insert">The plain insert text (quoting and schema qualification applied).</param>
        CompletionItem? Expand(in Candidate c, string insert);
    }

    /// <summary>Order after the score: Display OrdinalIgnoreCase, Display Ordinal, Kind, Detail (matcher-ranker.md section 6).</summary>
    internal sealed class CandidateComparer : IComparer<Candidate>
    {
        public static readonly CandidateComparer Instance = new CandidateComparer();

        public int Compare(Candidate x, Candidate y)
        {
            int c = string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
            if (c != 0) return c;
            c = string.CompareOrdinal(x.Name, y.Name);
            if (c != 0) return c;
            if (x.Kind != y.Kind) return x.Kind < y.Kind ? -1 : 1;
            if (ReferenceEquals(x.Detail, y.Detail)) return 0;
            if (x.Detail == null) return -1;
            if (y.Detail == null) return 1;
            return string.CompareOrdinal(x.Detail, y.Detail);
        }
    }

    /// <summary>Context weights (matcher-ranker.md section 6). Always below 1000, so the match kind dominates.</summary>
    internal static class Weights
    {
        public static int Of(ContextKind context, CompletionItemKind kind)
        {
            if (kind == CompletionItemKind.Snippet) return Of(context, CompletionItemKind.Keyword) - 1;
            switch (context)
            {
                case ContextKind.ObjectRef:
                    return ObjectLike(kind);
                case ContextKind.Member:
                    if (kind == CompletionItemKind.Column) return ColumnLike(kind);
                    if (kind == CompletionItemKind.DataType) return 900;
                    if (kind == CompletionItemKind.TableType) return 800;
                    return ObjectLike(kind);
                case ContextKind.ExecTarget:
                    switch (kind)
                    {
                        case CompletionItemKind.Procedure: return 900;
                        case CompletionItemKind.Synonym: return 700;
                        case CompletionItemKind.Schema: return 600;
                        case CompletionItemKind.Database: return 500;
                        case CompletionItemKind.Variable: return 300;
                        default: return 100;
                    }

                case ContextKind.ExecArgs:
                    switch (kind)
                    {
                        case CompletionItemKind.Parameter: return 900;
                        case CompletionItemKind.Variable: return 700;
                        case CompletionItemKind.Keyword: return 500;
                        default: return 400;
                    }

                case ContextKind.DataType:
                    switch (kind)
                    {
                        case CompletionItemKind.DataType: return 900;
                        case CompletionItemKind.TableType: return 800;
                        default: return 700;
                    }

                case ContextKind.Database:
                    return 900;
                case ContextKind.Variable:
                    return kind == CompletionItemKind.Variable ? 900 : 800;
                case ContextKind.Keyword:
                    return kind == CompletionItemKind.Keyword ? 900 : 700;
                default:
                    return ColumnLike(kind);
            }
        }

        private static int ObjectLike(CompletionItemKind kind)
        {
            switch (kind)
            {
                case CompletionItemKind.Cte: return 900;
                case CompletionItemKind.TempTable: return 880;
                case CompletionItemKind.TableVariable: return 870;
                case CompletionItemKind.Table: return 800;
                case CompletionItemKind.Procedure: return 800;
                case CompletionItemKind.Trigger: return 800;
                case CompletionItemKind.TableType: return 750;
                case CompletionItemKind.View: return 700;
                case CompletionItemKind.TableFunction: return 600;
                case CompletionItemKind.ScalarFunction: return 600;
                case CompletionItemKind.RowsetFunction: return 550;
                case CompletionItemKind.Synonym: return 500;
                case CompletionItemKind.AggregateFunction: return 500;
                case CompletionItemKind.Keyword: return 500;
                case CompletionItemKind.Schema: return 400;
                case CompletionItemKind.Database: return 300;
                default: return 100;
            }
        }

        private static int ColumnLike(CompletionItemKind kind)
        {
            switch (kind)
            {
                case CompletionItemKind.GroupByAll: return 999;
                case CompletionItemKind.JoinCondition: return 950;
                case CompletionItemKind.Column: return 900;
                case CompletionItemKind.Parameter: return 900;
                case CompletionItemKind.Alias: return 880;
                case CompletionItemKind.Variable: return 700;
                case CompletionItemKind.ScalarFunction: return 600;
                case CompletionItemKind.AggregateFunction: return 600;
                case CompletionItemKind.TableFunction: return 600;
                case CompletionItemKind.WindowFunction: return 550;
                case CompletionItemKind.Keyword: return 500;
                case CompletionItemKind.SystemVariable: return 400;
                default: return 100;
            }
        }
    }

    /// <summary>Scores candidates with the <see cref="Matcher"/>, keeps the best K, and materializes <see cref="CompletionItem"/>s only for those.</summary>
    internal sealed class Ranker : IDisposable
    {
        private const int MaxCapacity = 100000;

        private readonly ContextKind _context;
        private readonly string _filter;
        private readonly bool _ranked;
        private readonly bool _keepShortSubstrings;
        private TopK<Candidate> _top;

        public Ranker(ContextKind context, string filter, bool ranked, int maxItems, bool keepShortSubstrings = false)
        {
            _keepShortSubstrings = keepShortSubstrings;
            _context = context;
            _filter = filter ?? string.Empty;
            _ranked = ranked;
            int capacity = maxItems < 0 ? 0 : maxItems > MaxCapacity ? MaxCapacity : maxItems;
            Capacity = capacity;
            _top = new TopK<Candidate>(capacity, CandidateComparer.Instance);
        }

        public string Filter => _filter;

        /// <summary>Context this ranker weights for.</summary>
        public ContextKind Context => _context;

        /// <summary>Maximum number of kept candidates.</summary>
        public int Capacity { get; }

        /// <summary>True when scores order the result (the empty-filter order cache is valid only then).</summary>
        public bool Ranked => _ranked;

        /// <summary>True when more candidates were offered than <see cref="Capacity"/> keeps.</summary>
        public bool Capped => _top.Overflowed;

        /// <summary>Offers a candidate that already carries its final score (see <see cref="AddWeighted"/>).</summary>
        public void Offer(in Candidate c) => _top.Offer(_ranked ? c.Score : 0, in c);

        /// <summary>Drains the kept candidates in final order without building items.</summary>
        public Candidate[] DrainCandidates()
        {
            int n = _top.Count;
            if (n == 0) return Array.Empty<Candidate>();
            (int Score, Candidate Payload)[] buffer = ArrayPool<(int Score, Candidate Payload)>.Shared.Rent(n);
            try
            {
                _top.DrainSorted(new Span<(int Score, Candidate Payload)>(buffer, 0, n), CandidateComparer.Instance);
                var result = new Candidate[n];
                for (int i = 0; i < n; i++) result[i] = buffer[i].Payload;
                return result;
            }
            finally
            {
                ArrayPool<(int Score, Candidate Payload)>.Shared.Return(buffer, clearArray: true);
            }
        }

        /// <summary>Adds a candidate with the context weight of its kind.</summary>
        public void Add(string name, CompletionItemKind kind, int bonus = 0, string? detail = null, string? insert = null, byte flags = 0)
        {
            AddWeighted(name, kind, Weights.Of(_context, kind), bonus, detail, insert, flags);
        }

        /// <summary>Adds a candidate with an explicit weight.</summary>
        public void AddWeighted(string name, CompletionItemKind kind, int weight, int bonus, string? detail, string? insert, byte flags)
        {
            AddCore(name, kind, weight, bonus, detail, insert, flags, null, null);
        }

        /// <summary>
        /// Adds a catalog object or column that usage counts. <paramref name="du"/> may be null (no lookup; identity is still kept).
        /// Objects: identity is detail (schema) + name, <paramref name="owner"/> null (current database) or the other database.
        /// Columns: <paramref name="owner"/> names the database and the owning table.
        /// </summary>
        public void AddUsable(string name, CompletionItemKind kind, int bonus, string? detail, string? insert, byte flags,
            IDatabaseUsage? du, UsageOwner? owner)
        {
            AddCore(name, kind, Weights.Of(_context, kind), bonus, detail, insert, flags, du, owner);
        }

        private void AddCore(string name, CompletionItemKind kind, int weight, int bonus, string? detail, string? insert, byte flags,
            IDatabaseUsage? du, UsageOwner? owner)
        {
            if (name.Length == 0) return;
            MatchKind mk;
            int match = _keepShortSubstrings
                ? Matcher.Score(name.AsSpan(), _filter.AsSpan(), out mk)
                : Matcher.RankScore(name.AsSpan(), _filter.AsSpan(), out mk);
            if (match <= 0) return;
            if (kind == CompletionItemKind.Snippet)
            {
                // Snippet names are user-chosen and usually lowercase: the case-match step (Prefix over PrefixIgnoreCase) and the
                // length bonus must not lift a snippet above a keyword of the same match class. Exact name matches keep their class
                // (case-folded), so "ssf" still ranks first.
                if (mk == MatchKind.Exact) match -= 1000;
                else if (mk == MatchKind.Prefix) match = (int)MatchKind.PrefixIgnoreCase * 1000 - 200;
                else if (mk != MatchKind.ExactIgnoreCase) match = (int)mk * 1000 - 200;
            }

            int level = 0;
            if (du != null && _ranked && du.Count > 0)
            {
                if (owner?.Table == null) level = detail == null ? 0 : du.ObjectLevel(detail, name);
                else level = du.ColumnLevel(owner.Schema ?? string.Empty, owner.Table, name);
                if (level > 0) bonus += UsageBoost.Bonus(level, _filter.Length == 0);
            }

            // After ON nothing typed: FK / same-name join conditions stay above columns lifted by "most picked first".
            bonus += UsageBoost.JoinLift(kind, _filter.Length == 0); // always in Score: Present() subtracts it again

            int score = match + weight + bonus;
            var c = new Candidate
            {
                Name = name, Detail = detail, Insert = insert, Score = score, Kind = kind, Flags = flags,
                UsageLevel = (byte)level, Owner = owner,
            };
            _top.Offer(_ranked ? score : 0, in c);
        }

        /// <summary>
        /// Adds a candidate that also matches through abbreviations: the filter must be a case-insensitive prefix of an alias
        /// (typing "mm" finds "month"). The better of the name score and the alias score counts.
        /// </summary>
        public void AddWithAliases(string name, string[] aliases, CompletionItemKind kind, string? detail, byte flags)
        {
            int weight = Weights.Of(_context, kind);
            int match = _keepShortSubstrings
                ? Matcher.Score(name.AsSpan(), _filter.AsSpan(), out _)
                : Matcher.RankScore(name.AsSpan(), _filter.AsSpan(), out _);
            if (_filter.Length > 0)
            {
                for (int i = 0; i < aliases.Length; i++)
                {
                    string a = aliases[i];
                    if (a.Length < _filter.Length || string.Compare(a, 0, _filter, 0, _filter.Length, StringComparison.OrdinalIgnoreCase) != 0) continue;
                    int s = Matcher.Score(a.AsSpan(), _filter.AsSpan(), out _);
                    if (s > match) match = s;
                }
            }

            if (match <= 0) return;
            int score = match + weight;
            var c = new Candidate { Name = name, Detail = detail, Insert = null, Score = score, Kind = kind, Flags = flags };
            _top.Offer(_ranked ? score : 0, in c);
        }

        /// <summary>Drains the best entries in final order and builds the items.</summary>
        /// <param name="defaultSchema">Default schema of the catalog (null for script-local mode).</param>
        /// <param name="bracketAlways">Bracket every inserted name (the typed filter was bracketed).</param>
        /// <param name="expander">Builds expanded items for the kept candidates; null keeps plain items.</param>
        public CompletionItem[] Finish(string? defaultSchema, bool bracketAlways, IItemExpander? expander = null)
        {
            int n = _top.Count;
            if (n == 0) return Array.Empty<CompletionItem>();
            (int Score, Candidate Payload)[] buffer = ArrayPool<(int Score, Candidate Payload)>.Shared.Rent(n);
            try
            {
                _top.DrainSorted(new Span<(int Score, Candidate Payload)>(buffer, 0, n), CandidateComparer.Instance);
                var items = new CompletionItem[n];
                for (int i = 0; i < n; i++)
                {
                    items[i] = Materialize(in buffer[i].Payload, defaultSchema, bracketAlways, expander);
                    if (Usage != null && (buffer[i].Payload.Flags & CandidateFlags.Usage) != 0) AttachUsage(items[i], in buffer[i].Payload);
                }

                return items;
            }
            finally
            {
                ArrayPool<(int Score, Candidate Payload)>.Shared.Return(buffer, clearArray: true);
            }
        }

        public void Dispose() => _top.Dispose();

        /// <summary>Usage source of the request; null = "most picked first" is off.</summary>
        public IUsageScores? Usage { get; set; }

        /// <summary>Owner of usage-counted objects of the current database (null without a catalog).</summary>
        public UsageOwner? CurrentOwner { get; set; }

        private void AttachUsage(CompletionItem item, in Candidate c)
        {
            UsageOwner? owner = c.Owner ?? CurrentOwner;
            if (owner == null) return;
            if (c.Kind == CompletionItemKind.Column)
            {
                if (owner.Table == null) return;
            }
            else if (c.Detail == null)
            {
                return;
            }

            item.SetUsage(owner, c.UsageLevel);
        }

        private static CompletionItem Materialize(in Candidate c, string? defaultSchema, bool bracketAlways, IItemExpander? expander)
        {
            string insert;
            if ((c.Flags & CandidateFlags.Raw) != 0)
            {
                insert = c.Insert ?? c.Name;
            }
            else
            {
                string name = NameQuoting.Quote(c.Name, bracketAlways);
                string? schema = (c.Flags & CandidateFlags.SchemaInInsert) != 0 ? c.Insert : c.Detail;
                bool qualify = schema != null && schema.Length > 0
                    && ((c.Flags & CandidateFlags.AlwaysQualify) != 0
                        || ((c.Flags & CandidateFlags.Qualify) != 0 && !string.Equals(schema, defaultSchema, StringComparison.OrdinalIgnoreCase)));
                insert = qualify ? NameQuoting.Quote(schema!, bracketAlways) + "." + name : name;
            }

            if (expander != null)
            {
                CompletionItem? expanded = expander.Expand(in c, insert);
                if (expanded != null) return expanded;
            }

            if ((c.Flags & CandidateFlags.TabOnly) != 0) return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score, null, true);
            return new CompletionItem(c.Name, insert, c.Kind, c.Detail, c.Score);
        }
    }
}
