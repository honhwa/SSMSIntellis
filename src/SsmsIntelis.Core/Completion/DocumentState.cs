using System;
using SsmsIntelis.Core.Lexing;
using SsmsIntelis.Core.Statements;
using SsmsIntelis.Core.Text;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>Text and tokens of one document. Not thread-safe (E6).</summary>
    public sealed class DocumentState : IDisposable
    {
        private ITextSource _text;

        /// <summary>Creates the state and fully lexes <paramref name="initial"/>.</summary>
        /// <param name="initial">Initial text.</param>
        public DocumentState(ITextSource initial)
        {
            _text = initial ?? throw new ArgumentNullException(nameof(initial));
            Tokens = new TokenBuffer();
            try
            {
                Lexer.LexAll(initial, Tokens);
            }
            catch
            {
                Tokens.Dispose();
                throw;
            }

            Statements = new StatementIndex(Tokens, initial);
        }

        /// <summary>Current text.</summary>
        public ITextSource Text => _text;

        /// <summary>Tokens of the current text.</summary>
        public TokenBuffer Tokens { get; }

        /// <summary>Lazily built statement boundaries of the current text.</summary>
        public StatementIndex Statements { get; }

        /// <summary>Incremented on every change.</summary>
        public int Version { get; private set; }

        /// <summary>Applies an edit with an incremental relex.</summary>
        /// <param name="newText">Text after the edit.</param>
        /// <param name="change">The edit in old-text coordinates.</param>
        public void ApplyChange(ITextSource newText, TextChange change)
        {
            if (newText == null) throw new ArgumentNullException(nameof(newText));
            RelexResult relex = Lexer.Relex(newText, Tokens, change);
            _text = newText;
            Statements.Invalidate(relex, newText);
            Version++;
        }

        /// <summary>Replaces the text and relexes everything.</summary>
        /// <param name="text">New text.</param>
        public void Reset(ITextSource text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            Lexer.LexAll(text, Tokens);
            _text = text;
            Statements.Reset(text);
            Version++;
        }

        /// <summary>Releases the pooled token storage.</summary>
        public void Dispose() => Tokens.Dispose();
    }
}
