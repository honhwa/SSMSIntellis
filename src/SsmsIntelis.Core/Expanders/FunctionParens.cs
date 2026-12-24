using System;
using System.Collections.Generic;
using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>
    /// E3: "name()" (phase4.md section 4). Functions that take parameters, or whose parameter count is unknown, get the caret before
    /// ")"; functions known to take none (GETDATE, NEWID, PI, ROW_NUMBER, a user function without parameters) get it after ")"
    /// (SSMS-004 decision, 2026-12-23).
    /// </summary>
    internal static class FunctionParens
    {
        /// <summary>Built-in functions that take no arguments (optional arguments, e.g. RAND, DB_NAME, count as "has parameters").</summary>
        private static readonly HashSet<string> ZeroArgBuiltins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "GETDATE", "GETUTCDATE", "SYSDATETIME", "SYSUTCDATETIME", "SYSDATETIMEOFFSET", "CURRENT_TIMEZONE", "CURRENT_TIMEZONE_ID",
            "NEWID", "NEWSEQUENTIALID", "PI", "SCOPE_IDENTITY", "ROWCOUNT_BIG", "XACT_STATE",
            "ERROR_LINE", "ERROR_MESSAGE", "ERROR_NUMBER", "ERROR_PROCEDURE", "ERROR_SEVERITY", "ERROR_STATE",
            "HOST_NAME", "HOST_ID", "APP_NAME", "ORIGINAL_LOGIN", "ORIGINAL_DB_NAME", "CONTEXT_INFO",
            "CURRENT_REQUEST_ID", "CURRENT_TRANSACTION_ID", "MIN_ACTIVE_ROWVERSION", "GET_FILESTREAM_TRANSACTION_CONTEXT",
            "ROW_NUMBER", "RANK", "DENSE_RANK", "CUME_DIST", "PERCENT_RANK",
        };

        /// <summary>True for the item kinds that take parentheses.</summary>
        /// <param name="kind">Item kind.</param>
        public static bool AppliesTo(CompletionItemKind kind)
        {
            return kind == CompletionItemKind.ScalarFunction
                || kind == CompletionItemKind.AggregateFunction
                || kind == CompletionItemKind.WindowFunction
                || kind == CompletionItemKind.RowsetFunction
                || kind == CompletionItemKind.TableFunction;
        }

        /// <summary>True when the built-in function is known to take no arguments.</summary>
        public static bool IsZeroArgBuiltin(string name) => name != null && ZeroArgBuiltins.Contains(name);

        /// <summary>Builds the plan for an insert text.</summary>
        /// <param name="insert">The plain insert text.</param>
        /// <param name="noParameters">True when the function is known to take no parameters: caret after ")".</param>
        public static InsertPlan Build(string insert, bool noParameters = false)
        {
            string text = insert + "()";
            return new InsertPlan(text, null, noParameters ? text.Length : text.Length - 1);
        }
    }

    /// <summary>
    /// Lazy E3 plan: the parameter count is looked up (built-in list or catalog parameters of the owner) only when the item's text or
    /// plan is first read. Unknown count → caret inside.
    /// </summary>
    internal sealed class FunctionParensState : IInsertResolver
    {
        /// <summary>Aux marker of a built-in (raw) function item.</summary>
        public const string BuiltinMarker = "builtin";

        private readonly ISchemaCatalog? _owner;

        public FunctionParensState(ISchemaCatalog? owner)
        {
            _owner = owner;
        }

        public string Resolve(CompletionItem item, byte mode, string plain) => plain;

        public InsertPlan? ResolvePlan(CompletionItem item, string plain)
        {
            return FunctionParens.Build(plain, HasNoParameters(item));
        }

        private bool HasNoParameters(CompletionItem item)
        {
            try
            {
                if (string.Equals(item.Aux, BuiltinMarker, StringComparison.Ordinal)) return FunctionParens.IsZeroArgBuiltin(item.DisplayText);
                if (_owner == null) return false;
                string? schema = string.IsNullOrEmpty(item.Detail) ? null : item.Detail;
                if (!_owner.TryGetObject(schema, item.DisplayText, out CatalogObject obj)) return false;
                IReadOnlyList<CatalogParameter> ps = _owner.GetParameters(obj.Id);
                return ps != null && ps.Count == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
