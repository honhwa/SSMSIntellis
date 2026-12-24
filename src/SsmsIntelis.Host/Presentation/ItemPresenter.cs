using System.Collections.Generic;
using System;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Matching;

namespace SsmsIntelis.Host.Presentation
{
    /// <summary>One row of the suggestion box.</summary>
    public sealed class PresentedItem
    {
        /// <summary>Creates a row.</summary>
        public PresentedItem(string displayText, string insertText, string filterText, int sortIndex, string glyphId, string suffix,
            CompletionItemKind kind = CompletionItemKind.Keyword, int baseScore = 0, InsertPlan? plan = null, bool commitTabOnly = false)
        {
            Kind = kind;
            BaseScore = baseScore;
            DisplayText = displayText;
            _insert = insertText;
            _plan = plan;
            FilterText = filterText;
            SortIndex = sortIndex;
            GlyphId = glyphId;
            Suffix = suffix;
            CommitTabOnly = commitTabOnly;
        }

        /// <summary>Creates a row that reads the insert text and plan from <paramref name="source"/> on first use (lazy expansions stay lazy).</summary>
        internal PresentedItem(CompletionItem source, int sortIndex, string glyphId, int baseScore)
        {
            _source = source;
            Kind = source.Kind;
            BaseScore = baseScore;
            DisplayText = source.DisplayText;
            FilterText = source.DisplayText;
            SortIndex = sortIndex;
            GlyphId = glyphId;
            Suffix = source.Detail ?? string.Empty;
            CommitTabOnly = source.CommitTabOnly;
            UsageLevel = source.UsageLevel;
        }

        private readonly CompletionItem? _source;
        private volatile string? _insert;
        private InsertPlan? _plan;
        private volatile bool _planRead;

        /// <summary>Text shown in the row.</summary>
        public string DisplayText { get; }
        /// <summary>Text inserted on commit. Equals <see cref="Plan"/> text when a plan exists.</summary>
        public string InsertText
        {
            get
            {
                string? s = _insert;
                if (s != null) return s;
                s = _source!.InsertText;
                _insert = s;
                return s;
            }
        }

        /// <summary>Insert plan (placeholders, final caret), or null for a plain insert.</summary>
        public InsertPlan? Plan
        {
            get
            {
                if (_source == null) return _plan;
                if (!_planRead)
                {
                    _plan = _source.Plan;
                    _planRead = true;
                }

                return _plan;
            }
        }

        /// <summary>Only Tab commits this row; Enter and Space close the list and reach the editor.</summary>
        public bool CommitTabOnly { get; }
        /// <summary>Text the typed filter is matched against.</summary>
        public string FilterText { get; }
        /// <summary>Position in the Core order.</summary>
        public int SortIndex { get; }
        /// <summary>KnownMoniker name for the glyph.</summary>
        public string GlyphId { get; }
        /// <summary>Core item kind (tie-break).</summary>
        public CompletionItemKind Kind { get; }
        /// <summary>Core score minus the match score of the filter it was computed with and minus the usage bonus: context weight plus bonus.</summary>
        public int BaseScore { get; }
        /// <summary>"Most picked first" level (0 = never picked); a refilter adds <see cref="UsageBoost.Bonus"/> for the new filter.</summary>
        public int UsageLevel { get; }

        /// <summary>
        /// True and the identity when this row is a catalog object or column that usage counts (only for rows computed with a usage source).
        /// Pass it to <see cref="SsmsIntelis.Host.Completion.CompletionController.RecordUsage"/> after the row was committed.
        /// </summary>
        public bool TryGetUsage(out UsageRef usage)
        {
            if (_source == null)
            {
                usage = default(UsageRef);
                return false;
            }

            return _source.TryGetUsage(out usage);
        }
        /// <summary>Right-aligned detail text.</summary>
        public string Suffix { get; }
    }

    /// <summary>Maps Core items to rows.</summary>
    public static class ItemPresenter
    {
        /// <summary>Presents one item.</summary>
        /// <remarks>
        /// Glyph table (KnownMonikers name per kind): Keyword=IntellisenseKeyword, Database=Database, Schema=Namespace,
        /// Table=Table, View=View, TableFunction=TableFunction, ScalarFunction=Method, AggregateFunction=Sum,
        /// WindowFunction=Method, RowsetFunction=TableFunction, Procedure=StoredProcedure, Synonym=Synonym,
        /// Column=Column, Variable=LocalVariable, SystemVariable=GlobalVariable, Parameter=Parameter, DataType=Type,
        /// TableType=Table, TempTable=Table, TableVariable=Table, Cte=Table, Alias=Rename, JoinCondition=Join,
        /// GroupByAll=GroupBy, Trigger=Event, Snippet=Snippet, StarExpansion=SelectAll.
        /// </remarks>
        public static PresentedItem Present(CompletionItem item, int sortIndex, string filter = "")
        {
            int match = Matcher.Score(item.DisplayText.AsSpan(), filter.AsSpan(), out _);
            int usage = (item.UsageLevel > 0 ? UsageBoost.Bonus(item.UsageLevel, filter.Length == 0) : 0)
                + UsageBoost.JoinLift(item.Kind, filter.Length == 0);
            return new PresentedItem(item, sortIndex, GlyphFor(item.Kind), item.Score - match - usage);
        }

        /// <summary>Presents a list, keeping the Core order. <paramref name="filter"/> is the filter the items were ranked with.</summary>
        public static PresentedItem[] Present(IReadOnlyList<CompletionItem> items, string filter = "")
        {
            var r = new PresentedItem[items.Count];
            for (int i = 0; i < r.Length; i++) r[i] = Present(items[i], i, filter);
            return r;
        }

        /// <summary>The KnownMoniker name for a kind.</summary>
        public static string GlyphFor(CompletionItemKind kind)
        {
            switch (kind)
            {
                case CompletionItemKind.Keyword: return "IntellisenseKeyword";
                case CompletionItemKind.Database: return "Database";
                case CompletionItemKind.Schema: return "Namespace";
                case CompletionItemKind.Table: return "Table";
                case CompletionItemKind.View: return "View";
                case CompletionItemKind.TableFunction: return "TableFunction";
                case CompletionItemKind.ScalarFunction: return "Method";
                case CompletionItemKind.AggregateFunction: return "Sum";
                case CompletionItemKind.WindowFunction: return "Method";
                case CompletionItemKind.RowsetFunction: return "TableFunction";
                case CompletionItemKind.Procedure: return "StoredProcedure";
                case CompletionItemKind.Synonym: return "Synonym";
                case CompletionItemKind.Column: return "Column";
                case CompletionItemKind.Variable: return "LocalVariable";
                case CompletionItemKind.SystemVariable: return "GlobalVariable";
                case CompletionItemKind.Parameter: return "Parameter";
                case CompletionItemKind.DataType: return "Type";
                case CompletionItemKind.TableType: return "Table";
                case CompletionItemKind.TempTable: return "Table";
                case CompletionItemKind.TableVariable: return "Table";
                case CompletionItemKind.Cte: return "Table";
                case CompletionItemKind.Alias: return "Rename";
                case CompletionItemKind.JoinCondition: return "Join";
                case CompletionItemKind.GroupByAll: return "GroupBy";
                case CompletionItemKind.Trigger: return "Event";
                case CompletionItemKind.Snippet: return "Snippet";
                case CompletionItemKind.StarExpansion: return "SelectAll";
                default: return "Misc";
            }
        }
    }
}
