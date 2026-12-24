using System;
using System.Collections.Generic;
using System.Linq;

namespace SsmsIntelis.Host.Options
{
    /// <summary>
    /// D-027 keyboard chord arithmetic over DTE binding strings ("Scope::Ctrl+K, Ctrl+Q"). Pure: the Vsix feeds the
    /// bindings of every other command and logs the result (chord-conflict / chord-free).
    /// </summary>
    public static class Chords
    {
        /// <summary>Scopes that are active in the SQL query editor and therefore block a chord there.</summary>
        public static bool IsEditorScope(string scope) =>
            string.Equals(scope, "Global", StringComparison.OrdinalIgnoreCase) || string.Equals(scope, "Text Editor", StringComparison.OrdinalIgnoreCase);

        /// <summary>Splits "Scope::keys"; a binding without "::" has an empty scope.</summary>
        public static void Split(string binding, out string scope, out string keys)
        {
            int sep = binding.IndexOf("::", StringComparison.Ordinal);
            scope = sep >= 0 ? binding.Substring(0, sep).Trim() : string.Empty;
            keys = sep >= 0 ? binding.Substring(sep + 2) : binding;
        }

        /// <summary>Strokes with modifiers in a fixed order: "Shift+Ctrl+K, ctrl+q" → "CTRL+SHIFT+K, CTRL+Q".</summary>
        public static string Normalize(string keys)
        {
            string[] strokes = keys.Split(',');
            for (int s = 0; s < strokes.Length; s++)
            {
                string[] parts = strokes[s].Split('+').Select(p => p.Trim().ToUpperInvariant()).Where(p => p.Length > 0).ToArray();
                if (parts.Length == 0) { strokes[s] = string.Empty; continue; }
                string key = parts[parts.Length - 1];
                var mods = parts.Take(parts.Length - 1).OrderBy(Rank).ToList();
                mods.Add(key);
                strokes[s] = string.Join("+", mods);
            }

            return string.Join(", ", strokes.Where(x => x.Length > 0));
        }

        /// <summary>
        /// True when <paramref name="binding"/> takes <paramref name="chord"/> away: the same keys in any scope, or (in an
        /// editor scope) a single stroke equal to the chord's first stroke, or a two-stroke chord starting with our single stroke.
        /// </summary>
        public static bool Blocks(string binding, string chord)
        {
            Split(binding, out string scope, out string keys);
            string b = Normalize(keys), c = Normalize(chord);
            if (b.Length == 0) return false;
            if (b == c) return true;
            if (!IsEditorScope(scope)) return false;
            return First(c) == b || First(b) == c;
        }

        /// <summary>Candidate chords that no binding in <paramref name="otherBindings"/> blocks, in candidate order.</summary>
        public static List<string> Free(IEnumerable<string> otherBindings, IEnumerable<string> candidates)
        {
            var full = new HashSet<string>(StringComparer.Ordinal);
            var singles = new HashSet<string>(StringComparer.Ordinal);
            var prefixes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string binding in otherBindings)
            {
                if (string.IsNullOrEmpty(binding)) continue;
                Split(binding, out string scope, out string keys);
                if (!IsEditorScope(scope)) continue;
                string n = Normalize(keys);
                if (n.Length == 0) continue;
                full.Add(n);
                string first = First(n);
                if (first == n) singles.Add(n);
                else prefixes.Add(first);
            }

            var free = new List<string>();
            foreach (string candidate in candidates)
            {
                string n = Normalize(candidate);
                string first = First(n);
                bool blocked = full.Contains(n) || (first == n ? prefixes.Contains(n) : singles.Contains(first));
                if (!blocked) free.Add(candidate);
            }

            return free;
        }

        /// <summary>The probe set: Ctrl+Shift+Alt+[A–Z, 0–9], Ctrl+Alt+[A–Z], Ctrl+K / Ctrl+Q / Ctrl+E followed by Ctrl+[A–Z].</summary>
        public static IEnumerable<string> Candidates()
        {
            const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            foreach (char c in letters + "0123456789") yield return "Ctrl+Shift+Alt+" + c;
            foreach (char c in letters) yield return "Ctrl+Alt+" + c;
            foreach (string prefix in new[] { "Ctrl+K", "Ctrl+Q", "Ctrl+E" })
                foreach (char c in letters) yield return prefix + ", Ctrl+" + c;
        }

        /// <summary>
        /// J1: the &lt;UserShortcuts&gt; of a CurrentSettings.vssettings file as (command, "Scope::keys") pairs. VS keeps these
        /// even for commands that no longer exist, and they win over an extension's default binding for the same chord and
        /// scope, so the toggle binding is silently dropped while DTE shows no other owner. RemoveShortcut entries are
        /// returned with a leading '-' on the command name. Malformed input yields what was read so far.
        /// </summary>
        public static List<KeyValuePair<string, string>> UserShortcuts(string vssettingsXml)
        {
            var list = new List<KeyValuePair<string, string>>();
            if (string.IsNullOrEmpty(vssettingsXml)) return list;
            try
            {
                var settings = new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit, XmlResolver = null };
                using (var r = System.Xml.XmlReader.Create(new System.IO.StringReader(vssettingsXml), settings))
                {
                    bool inUser = false;
                    r.Read();
                    while (!r.EOF)
                    {
                        if (r.NodeType == System.Xml.XmlNodeType.Element && r.LocalName == "UserShortcuts") { inUser = !r.IsEmptyElement; r.Read(); continue; }
                        if (r.NodeType == System.Xml.XmlNodeType.EndElement && r.LocalName == "UserShortcuts") { inUser = false; r.Read(); continue; }
                        bool remove = r.LocalName == "RemoveShortcut";
                        if (!inUser || r.NodeType != System.Xml.XmlNodeType.Element || (!remove && r.LocalName != "Shortcut")) { r.Read(); continue; }
                        string command = r.GetAttribute("Command") ?? string.Empty;
                        string scope = r.GetAttribute("Scope") ?? string.Empty;
                        string keys = r.ReadElementContentAsString(); // moves past the element (no extra Read)
                        if (keys.Length > 0) list.Add(new KeyValuePair<string, string>((remove ? "-" : string.Empty) + command, scope + "::" + keys));
                    }
                }
            }
            catch (System.Xml.XmlException)
            {
            }

            return list;
        }

        private static string First(string normalized)
        {
            int comma = normalized.IndexOf(',');
            return comma < 0 ? normalized : normalized.Substring(0, comma);
        }

        private static int Rank(string modifier)
        {
            switch (modifier)
            {
                case "CTRL": return 0;
                case "SHIFT": return 1;
                case "ALT": return 2;
                default: return 3;
            }
        }
    }
}
