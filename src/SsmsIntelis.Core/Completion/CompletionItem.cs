namespace SsmsIntelis.Core.Completion
{
    /// <summary>Builds the final insert text of a lazily expanded item.</summary>
    internal interface IInsertResolver
    {
        /// <summary>Returns the final text.</summary>
        /// <param name="item">The item.</param>
        /// <param name="mode">The expansion mode.</param>
        /// <param name="plain">The plain insert text.</param>
        string Resolve(CompletionItem item, byte mode, string plain);

        /// <summary>Builds the insert plan of a <see cref="CompletionItem.ModePlan"/> item, or null to keep the plain text.</summary>
        /// <param name="item">The item.</param>
        /// <param name="plain">The plain insert text.</param>
        InsertPlan? ResolvePlan(CompletionItem item, string plain);
    }

    /// <summary>One completion candidate.</summary>
    public sealed class CompletionItem
    {
        /// <summary>Creates an item.</summary>
        /// <param name="displayText">Text shown in the list.</param>
        /// <param name="insertText">Text inserted on commit.</param>
        /// <param name="kind">Item kind.</param>
        /// <param name="detail">Optional detail text.</param>
        /// <param name="score">Ranking score (higher is better).</param>
        public CompletionItem(string displayText, string insertText, CompletionItemKind kind, string? detail, int score)
        {
            DisplayText = displayText;
            _insert = insertText;
            Kind = kind;
            Detail = detail;
            Score = score;
        }

        /// <summary>Creates an item with a multi-line insert plan.</summary>
        /// <param name="displayText">Text shown in the list.</param>
        /// <param name="insertText">Text inserted on commit; must equal <paramref name="plan"/> text when a plan is given.</param>
        /// <param name="kind">Item kind.</param>
        /// <param name="detail">Optional detail text.</param>
        /// <param name="score">Ranking score (higher is better).</param>
        /// <param name="plan">Insert plan, or null for a plain insert.</param>
        /// <param name="commitTabOnly">Only Tab commits; Enter and Space dismiss and pass through.</param>
        /// <exception cref="System.ArgumentException">The plan text differs from <paramref name="insertText"/>.</exception>
        public CompletionItem(string displayText, string insertText, CompletionItemKind kind, string? detail, int score, InsertPlan? plan, bool commitTabOnly)
            : this(displayText, insertText, kind, detail, score)
        {
            if (plan != null && !string.Equals(plan.Text, insertText, System.StringComparison.Ordinal))
            {
                throw new System.ArgumentException("InsertText must equal Plan.Text.", nameof(insertText));
            }

            _plan = plan;
            CommitTabOnly = commitTabOnly;
        }

        // Expansion modes: the text (and for FunctionParens the plan) is built on first read, so a list of 500 items
        // allocates the strings only for the items that are actually inserted (CORE-011).
        internal const byte ModeAlias = 1;
        internal const byte ModeQualify = 2;
        internal const byte ModeParens = 3;
        private const byte ModeParensText = 4;
        internal const byte ModePlan = 5;

        private string _insert;
        private InsertPlan? _plan;
        private IInsertResolver? _resolver;
        private string? _aux;
        private byte _mode;

        /// <summary>Creates an item whose insert text is built on first use by <paramref name="resolver"/>.</summary>
        /// <param name="displayText">Text shown in the list.</param>
        /// <param name="plainInsert">The plain insert text.</param>
        /// <param name="kind">Item kind.</param>
        /// <param name="detail">Optional detail text.</param>
        /// <param name="score">Ranking score.</param>
        /// <param name="resolver">Builds the final text.</param>
        /// <param name="mode">One of the Mode constants.</param>
        /// <param name="aux">Extra value for the resolver (the qualifier of a column).</param>
        internal CompletionItem(string displayText, string plainInsert, CompletionItemKind kind, string? detail, int score, IInsertResolver resolver, byte mode, string? aux)
            : this(displayText, plainInsert, kind, detail, score)
        {
            _resolver = resolver;
            _mode = mode;
            _aux = aux;
        }

        /// <summary>Secondary value for the resolver (the qualifier of a column).</summary>
        internal string? Aux => _aux;

        private string ResolveText()
        {
            byte mode = _mode;
            if (mode == ModeAlias || mode == ModeQualify)
            {
                string text = _resolver!.Resolve(this, mode, _insert);
                _insert = text;
                _mode = 0;
            }
            else if (mode == ModeParens)
            {
                _insert = _insert + "()";
                _mode = ModeParensText;
            }
            else if (mode == ModePlan)
            {
                InsertPlan? plan = _resolver!.ResolvePlan(this, _insert);
                _mode = 0;
                if (plan != null)
                {
                    _plan = plan;
                    _insert = plan.Text;
                }
            }

            return _insert;
        }

        /// <summary>Insert plan; null means plain <see cref="InsertText"/>. When set, InsertText equals Plan.Text.</summary>
        public InsertPlan? Plan
        {
            get
            {
                if (_mode == ModePlan) ResolveText();
                else if (_mode == ModeParens || _mode == ModeParensText)
                {
                    string text = ResolveText();
                    _plan = new InsertPlan(text, null, text.Length - 1);
                    _mode = 0;
                }

                return _plan;
            }
        }

        /// <summary>Only Tab commits; Enter and Space dismiss and pass through.</summary>
        public bool CommitTabOnly { get; }

        /// <summary>Text shown in the list.</summary>
        public string DisplayText { get; }

        /// <summary>Text inserted on commit.</summary>
        public string InsertText => _mode == 0 ? _insert : ResolveText();

        /// <summary>Item kind.</summary>
        public CompletionItemKind Kind { get; }

        /// <summary>Optional detail text.</summary>
        public string? Detail { get; }

        /// <summary>Ranking score (higher is better).</summary>
        public int Score { get; }

        // One shared owner reference plus two small values keep the per-item cost low (lists hold up to thousands of items).
        private UsageOwner? _usageOwner;
        private byte _usageLevel;

        /// <summary>
        /// Usage level (0 to <see cref="UsageBoost.MaxLevel"/>) included in <see cref="Score"/>; 0 when unused or usage is off.
        /// The part of the score that comes from it is <c>UsageBoost.Bonus(UsageLevel, filterWasEmpty)</c>.
        /// </summary>
        public int UsageLevel => _usageLevel;

        internal void SetUsage(UsageOwner owner, int level)
        {
            _usageOwner = owner;
            _usageLevel = (byte)level;
        }

        /// <summary>
        /// True (and the identity) when the item is a catalog object or column that "most picked first" counts, and
        /// <see cref="CompletionOptions.Usage"/> was set for the request.
        /// </summary>
        public bool TryGetUsage(out UsageRef usage)
        {
            UsageOwner? owner = _usageOwner;
            if (owner == null)
            {
                usage = default(UsageRef);
                return false;
            }

            usage = Kind == CompletionItemKind.Column
                ? new UsageRef(UsageGroup.Column, owner.Database, owner.Schema ?? string.Empty, owner.Table ?? string.Empty, DisplayText)
                : new UsageRef(UsageGroup.Object, owner.Database, Detail ?? string.Empty, DisplayText, null);
            return true;
        }
    }
}
