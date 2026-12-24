using System;
using System.Collections.Generic;
using System.Linq;

namespace SsmsIntelis.Metadata.Loading
{
    /// <summary>Include/exclude lists for servers and databases. '*' matches any run of characters, comparison is ordinal-ignore-case, exclude wins.</summary>
    public sealed class ConnectionFilter
    {
        private readonly string[] _incServers, _excServers, _incDbs, _excDbs;

        /// <summary>Creates a filter; null or empty include lists allow everything.</summary>
        public ConnectionFilter(IEnumerable<string>? includeServers = null, IEnumerable<string>? excludeServers = null,
            IEnumerable<string>? includeDatabases = null, IEnumerable<string>? excludeDatabases = null)
        {
            _incServers = Clean(includeServers);
            _excServers = Clean(excludeServers);
            _incDbs = Clean(includeDatabases);
            _excDbs = Clean(excludeDatabases);
        }

        /// <summary>True when metadata may be loaded for the pair.</summary>
        public bool IsAllowed(string server, string database)
        {
            server = server ?? string.Empty;
            database = database ?? string.Empty;
            if (Any(_excServers, server) || Any(_excDbs, database)) return false;
            if (_incServers.Length > 0 && !Any(_incServers, server)) return false;
            if (_incDbs.Length > 0 && !Any(_incDbs, database)) return false;
            return true;
        }

        /// <summary>True for an ONLINE database the login can access (from sys.databases state_desc and HAS_DBACCESS).</summary>
        public static bool IsUsable(string stateDesc, bool hasAccess) =>
            hasAccess && string.Equals(stateDesc, "ONLINE", StringComparison.OrdinalIgnoreCase);

        /// <summary>Ordinal-ignore-case wildcard match; '*' only.</summary>
        public static bool Matches(string pattern, string text)
        {
            int p = 0, t = 0, star = -1, mark = 0;
            while (t < text.Length)
            {
                if (p < pattern.Length && pattern[p] == '*') { star = p++; mark = t; }
                else if (p < pattern.Length && char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(text[t])) { p++; t++; }
                else if (star >= 0) { p = star + 1; t = ++mark; }
                else return false;
            }
            while (p < pattern.Length && pattern[p] == '*') p++;
            return p == pattern.Length;
        }

        private static bool Any(string[] patterns, string text)
        {
            foreach (var p in patterns) if (Matches(p, text)) return true;
            return false;
        }

        private static string[] Clean(IEnumerable<string>? l) =>
            l == null ? new string[0] : l.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()).ToArray();
    }
}
