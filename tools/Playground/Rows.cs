namespace SsmsIntelis.Playground
{
    /// <summary>Completions tab row.</summary>
    public sealed class CompletionRow
    {
        public string DisplayText { get; set; }
        public string Kind { get; set; }
        public string Detail { get; set; }
        public int Score { get; set; }
        public string InsertText { get; set; }
    }

    /// <summary>Context tab row.</summary>
    public sealed class ContextRow
    {
        public string Name { get; set; }
        public string Value { get; set; }
    }

    /// <summary>Tokens tab row.</summary>
    public sealed class TokenRow
    {
        public int Index { get; set; }
        public string Kind { get; set; }
        public string Flags { get; set; }
        public string Keyword { get; set; }
        public string Text { get; set; }
        public string Span { get; set; }
        public bool IsCaret { get; set; }
    }
}
