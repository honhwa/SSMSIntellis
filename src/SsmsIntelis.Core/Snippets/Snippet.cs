namespace SsmsIntelis.Core.Snippets
{
    /// <summary>A named insertion template. Immutable.</summary>
    public sealed class Snippet
    {
        /// <summary>Creates a snippet.</summary>
        /// <param name="name">Trigger name.</param>
        /// <param name="description">Short description for the list.</param>
        /// <param name="body">Template body.</param>
        public Snippet(string name, string description, string body)
        {
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            Body = body ?? string.Empty;
        }

        /// <summary>Trigger name.</summary>
        public string Name { get; }

        /// <summary>Short description.</summary>
        public string Description { get; }

        /// <summary>Template body.</summary>
        public string Body { get; }
    }
}
