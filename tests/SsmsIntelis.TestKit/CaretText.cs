using System;

namespace SsmsIntelis.TestKit
{
    /// <summary>Parses test strings that contain a caret marker.</summary>
    public static class CaretText
    {
        /// <summary>Removes the single marker and returns the text and the caret offset.</summary>
        /// <param name="textWithMarker">Text with exactly one marker.</param>
        /// <param name="marker">Marker char; T-SQL uses '|' as bitwise OR, so tests may pass another one.</param>
        public static (string Text, int Caret) Parse(string textWithMarker, char marker = '|')
        {
            if (textWithMarker == null) throw new ArgumentNullException(nameof(textWithMarker));
            int first = textWithMarker.IndexOf(marker);
            if (first < 0)
                throw new ArgumentException("Text contains no caret marker '" + marker + "'.", nameof(textWithMarker));
            if (textWithMarker.IndexOf(marker, first + 1) >= 0)
                throw new ArgumentException("Text contains more than one caret marker '" + marker + "'.", nameof(textWithMarker));
            return (textWithMarker.Remove(first, 1), first);
        }
    }
}
