using System.Collections.Generic;
using SsmsIntelis.Core.Completion;

namespace SsmsIntelis.Core.Expanders
{
    /// <summary>Per-request state of the lazy alias and qualifier texts. Holds no document references (the request's document may be disposed).</summary>
    internal sealed class ExpansionState : IInsertResolver
    {
        private readonly AliasOptions _alias;
        private readonly List<string> _used;
        private readonly bool _bracketAlways;

        public ExpansionState(AliasOptions alias, List<string> used, bool bracketAlways)
        {
            _alias = alias;
            _used = used;
            _bracketAlways = bracketAlways;
        }

        public InsertPlan? ResolvePlan(CompletionItem item, string plain) => null;

        public string Resolve(CompletionItem item, byte mode, string plain)
        {
            if (mode == CompletionItem.ModeAlias)
            {
                CompletionItemKind k = item.Kind;
                string? schema = k == CompletionItemKind.Table || k == CompletionItemKind.View || k == CompletionItemKind.Synonym ? item.Detail : null;
                return AliasGenerator.Compose(plain, schema, item.DisplayText, _alias, _used);
            }

            return ColumnQualifier.Qualify(item.Aux ?? string.Empty, plain, _bracketAlways);
        }
    }
}
