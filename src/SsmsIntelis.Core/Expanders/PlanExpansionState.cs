using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>
    /// Per-request state of the lazy INSERT and EXEC plans. The catalog lookup (columns or parameters) happens when an item's
    /// text or plan is first read, so only inserted items pay for it. Holds no document references.
    /// </summary>
    internal sealed class PlanExpansionState : IInsertResolver
    {
        private readonly ISchemaCatalog? _owner;
        private readonly bool _exec;
        private readonly bool _includeIdentity;
        private readonly bool _withValues;
        private readonly string _indent;

        public PlanExpansionState(ISchemaCatalog? owner, bool exec, bool includeIdentity, bool withValues, string indent)
        {
            _owner = owner;
            _exec = exec;
            _includeIdentity = includeIdentity;
            _withValues = withValues;
            _indent = indent;
        }

        public string Resolve(CompletionItem item, byte mode, string plain) => plain;

        public InsertPlan? ResolvePlan(CompletionItem item, string plain)
        {
            try
            {
                string? schema = string.IsNullOrEmpty(item.Detail) ? null : item.Detail;
                if (_exec)
                {
                    if (schema != null && SystemObjectIndex.TryGet(schema, item.DisplayText, out CatalogObject sys))
                    {
                        return ExecExpander.Build(plain, BuiltinCatalog.Default.GetSystemParameters(sys.Id), _indent);
                    }

                    if (_owner == null || !_owner.TryGetObject(schema, item.DisplayText, out CatalogObject obj)) return null;
                    return ExecExpander.Build(plain, _owner.GetParameters(obj.Id), _indent);
                }

                if (_owner == null || !_owner.TryGetObject(schema, item.DisplayText, out CatalogObject t)) return null;
                return InsertExpander.Build(plain, _owner.GetColumns(t.Id), _includeIdentity, _withValues, _indent);
            }
            catch (System.Exception)
            {
                return null;
            }
        }
    }
}
