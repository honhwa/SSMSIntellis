using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Core.Snippets;
using SsmsIntelis.Metadata.Loading;

namespace SsmsIntelis.Host.Options
{
    /// <summary>Which keys commit the selected completion item.</summary>
    public enum CommitKeys
    {
        /// <summary>Tab only.</summary>
        Tab,
        /// <summary>Enter only.</summary>
        Enter,
        /// <summary>Tab and Enter.</summary>
        TabAndEnter,
    }

    /// <summary>Immutable user options. Call <see cref="Validate"/> after loading to clamp out-of-range values.</summary>
    public sealed class IntelisOptions
    {
        /// <summary>Upper bound of <see cref="MaxItems"/>.</summary>
        public const int MaxItemsLimit = 5000;

        /// <summary>Lower bound of <see cref="MaxReferencedDatabases"/>.</summary>
        public const int MaxReferencedDatabasesMin = 1;

        /// <summary>Upper bound of <see cref="MaxReferencedDatabases"/>.</summary>
        public const int MaxReferencedDatabasesMax = 32;

        /// <summary>Default of <see cref="AliasIgnorePrefixes"/>.</summary>
        public const string DefaultAliasIgnorePrefixes = "tbl;vw";

        /// <summary>
        /// Default of <see cref="UserSnippetFolder"/>: <c>%LOCALAPPDATA%\SsmsIntelis\Snippets</c>. Only builds the path text,
        /// never touches the disk.
        /// </summary>
        public static string DefaultUserSnippetFolder { get; } = BuildDefaultUserFolder();

        /// <summary>Creates options; every argument defaults to the shipped default.</summary>
        public IntelisOptions(bool enabled = true, int autoShowDelayMs = 0, CommitKeys commitKeys = CommitKeys.TabAndEnter,
            bool commitOnSpace = false, int maxItems = 500, string? serverInclude = null, string? serverExclude = null,
            string? databaseInclude = null, string? databaseExclude = null, bool fileLog = false,
            bool aliasEnabled = true, bool aliasIncludeAs = false, string? aliasIgnorePrefixes = null, string? customAliases = null,
            ColumnQualification qualifyColumns = ColumnQualification.WhenAmbiguous, bool addFunctionParentheses = true,
            bool expandStar = true, bool expandInsert = true, bool insertIncludeIdentity = false, bool expandExec = true,
            JoinRules joinConditions = JoinRules.All, bool crossDatabase = true, bool snippetsEnabled = true,
            string? userSnippetFolder = null, string? teamSnippetFolder = null, int maxReferencedDatabases = 8,
            AliasCase aliasCase = AliasCase.Lower, bool usageRanking = true,
            bool uppercaseKeywords = true, bool aliasSchemaPrefix = true)
        {
            AliasSchemaPrefix = aliasSchemaPrefix;
            UppercaseKeywords = uppercaseKeywords;
            UsageRanking = usageRanking;
            AliasCase = aliasCase;
            Enabled = enabled;
            AutoShowDelayMs = autoShowDelayMs;
            CommitKeys = commitKeys;
            CommitOnSpace = commitOnSpace;
            MaxItems = maxItems;
            ServerInclude = serverInclude ?? string.Empty;
            ServerExclude = serverExclude ?? string.Empty;
            DatabaseInclude = databaseInclude ?? string.Empty;
            DatabaseExclude = databaseExclude ?? string.Empty;
            FileLog = fileLog;
            AliasEnabled = aliasEnabled;
            AliasIncludeAs = aliasIncludeAs;
            AliasIgnorePrefixes = aliasIgnorePrefixes ?? DefaultAliasIgnorePrefixes;
            CustomAliases = customAliases ?? string.Empty;
            QualifyColumns = qualifyColumns;
            AddFunctionParentheses = addFunctionParentheses;
            ExpandStar = expandStar;
            ExpandInsert = expandInsert;
            InsertIncludeIdentity = insertIncludeIdentity;
            ExpandExec = expandExec;
            JoinConditions = joinConditions;
            CrossDatabase = crossDatabase;
            SnippetsEnabled = snippetsEnabled;
            UserSnippetFolder = userSnippetFolder ?? DefaultUserSnippetFolder;
            TeamSnippetFolder = teamSnippetFolder ?? string.Empty;
            MaxReferencedDatabases = maxReferencedDatabases;
        }

        /// <summary>The shipped defaults.</summary>
        public static IntelisOptions Default { get; } = new IntelisOptions();

        /// <summary>Master switch (P-22).</summary>
        public bool Enabled { get; private set; }
        /// <summary>Delay before the popup auto-shows, 0 to 1000 ms.</summary>
        public int AutoShowDelayMs { get; private set; }
        /// <summary>Commit keys.</summary>
        public CommitKeys CommitKeys { get; private set; }
        /// <summary>Whether Space commits the selection.</summary>
        public bool CommitOnSpace { get; private set; }
        /// <summary>Maximum items per list.</summary>
        public int MaxItems { get; private set; }
        /// <summary>Server include patterns (META-003 syntax, separated by ';', ',' or newline).</summary>
        public string ServerInclude { get; private set; }
        /// <summary>Server exclude patterns.</summary>
        public string ServerExclude { get; private set; }
        /// <summary>Database include patterns.</summary>
        public string DatabaseInclude { get; private set; }
        /// <summary>Database exclude patterns.</summary>
        public string DatabaseExclude { get; private set; }
        /// <summary>Write the diagnostics log to a file.</summary>
        public bool FileLog { get; private set; }

        /// <summary>Append an alias after table-like names (default true).</summary>
        public bool AliasEnabled { get; private set; }
        /// <summary>Write "AS" before the alias (default false).</summary>
        public bool AliasIncludeAs { get; private set; }
        /// <summary>Letter case of generated aliases (default Lower).</summary>
        public AliasCase AliasCase { get; private set; }
        /// <summary>Start generated aliases with the schema's first letter, except dbo (default true).</summary>
        public bool AliasSchemaPrefix { get; private set; }
        /// <summary>Name prefixes ignored when building an alias, separated by ';', ',' or newline (default "tbl;vw").</summary>
        public string AliasIgnorePrefixes { get; private set; }
        /// <summary>Fixed aliases: <c>schema.name=alias;name=alias</c>; bad entries are dropped by <see cref="Validate"/>.</summary>
        public string CustomAliases { get; private set; }
        /// <summary>When suggested columns carry their alias (default WhenAmbiguous).</summary>
        public ColumnQualification QualifyColumns { get; private set; }
        /// <summary>Append "()" to inserted functions (default true).</summary>
        public bool AddFunctionParentheses { get; private set; }
        /// <summary>Offer to expand "*" (default true).</summary>
        public bool ExpandStar { get; private set; }
        /// <summary>Expand INSERT column and VALUES lists (default true).</summary>
        public bool ExpandInsert { get; private set; }
        /// <summary>Include identity columns in INSERT expansion (default false).</summary>
        public bool InsertIncludeIdentity { get; private set; }
        /// <summary>Expand EXEC with its parameters (default true).</summary>
        public bool ExpandExec { get; private set; }
        /// <summary>Join-condition sources (default all).</summary>
        public JoinRules JoinConditions { get; private set; }
        /// <summary>Offer names from other databases (default true).</summary>
        public bool CrossDatabase { get; private set; }
        /// <summary>Offer snippets (default true).</summary>
        public bool SnippetsEnabled { get; private set; }
        /// <summary>User snippet folder (default <see cref="DefaultUserSnippetFolder"/>); never created by us.</summary>
        public string UserSnippetFolder { get; private set; }
        /// <summary>Team snippet folder (default empty = none).</summary>
        public string TeamSnippetFolder { get; private set; }
        /// <summary>Referenced databases kept loaded per server and principal, 1 to 32 (default 8).</summary>
        public int MaxReferencedDatabases { get; private set; }
        /// <summary>"Most picked first": record committed objects and columns and rank used ones higher (default true). Off records nothing and applies no bonus.</summary>
        public bool UsageRanking { get; private set; }
        /// <summary>Typing a space, "(", ";", "," or ")" after a reserved keyword makes it upper case (default true).</summary>
        public bool UppercaseKeywords { get; private set; }

        /// <summary>Returns a copy with all values clamped into their valid range and text lists cleaned.</summary>
        public IntelisOptions Validate()
        {
            IntelisOptions o = Copy();
            o.AutoShowDelayMs = AutoShowDelayMs < 0 ? 0 : (AutoShowDelayMs > 1000 ? 1000 : AutoShowDelayMs);
            o.MaxItems = MaxItems < 1 ? 1 : (MaxItems > MaxItemsLimit ? MaxItemsLimit : MaxItems);
            o.CommitKeys = Enum.IsDefined(typeof(CommitKeys), CommitKeys) ? CommitKeys : CommitKeys.TabAndEnter;
            o.QualifyColumns = Enum.IsDefined(typeof(ColumnQualification), QualifyColumns) ? QualifyColumns : ColumnQualification.WhenAmbiguous;
            o.AliasCase = Enum.IsDefined(typeof(AliasCase), AliasCase) ? AliasCase : AliasCase.Lower;
            o.JoinConditions = ((int)JoinConditions & ~(int)JoinRules.All) == 0 ? JoinConditions : JoinRules.All;
            o.MaxReferencedDatabases = MaxReferencedDatabases < MaxReferencedDatabasesMin ? MaxReferencedDatabasesMin
                : (MaxReferencedDatabases > MaxReferencedDatabasesMax ? MaxReferencedDatabasesMax : MaxReferencedDatabases);
            o.AliasIgnorePrefixes = string.Join(";", ParsePrefixes(AliasIgnorePrefixes));
            o.CustomAliases = FormatAliases(ParseCustomAliases(CustomAliases));
            string user = (UserSnippetFolder ?? string.Empty).Trim();
            o.UserSnippetFolder = user.Length == 0 ? DefaultUserSnippetFolder : user;
            o.TeamSnippetFolder = (TeamSnippetFolder ?? string.Empty).Trim();
            return o;
        }

        /// <summary>A copy with <see cref="Enabled"/> replaced (the Enable suggestions toggle, P-22).</summary>
        public IntelisOptions WithEnabled(bool enabled)
        {
            IntelisOptions o = Copy();
            o.Enabled = enabled;
            return o;
        }

        /// <summary>Core options for the engine; <paramref name="errorSink"/> receives engine exceptions.</summary>
        /// <param name="errorSink">Receives engine exceptions.</param>
        /// <param name="snippets">Snippet catalog, used only when <see cref="SnippetsEnabled"/>; null keeps the engine default (none).</param>
        /// <param name="snippetVariable">Resolves snippet variables (DATE, TIME, USER, MACHINE, DBNAME); null means empty values.</param>
        /// <param name="usage">Usage levels of the connected server, used only when <see cref="UsageRanking"/>; null keeps the plain ranking.</param>
        public CompletionOptions ToCompletionOptions(Action<Exception>? errorSink = null, SnippetCatalog? snippets = null,
            Func<string, string>? snippetVariable = null, IUsageScores? usage = null)
        {
            IntelisOptions v = Validate();
            var o = new CompletionOptions { MaxItems = v.MaxItems };
            o.Alias = new AliasOptions
            {
                Enabled = v.AliasEnabled,
                IncludeAs = v.AliasIncludeAs,
                Case = v.AliasCase,
                SchemaPrefix = v.AliasSchemaPrefix,
                IgnorePrefixes = ParsePrefixes(v.AliasIgnorePrefixes).ToArray(),
                Custom = ParseCustomAliases(v.CustomAliases),
            };
            o.QualifyColumns = v.QualifyColumns;
            o.AddFunctionParentheses = v.AddFunctionParentheses;
            o.ExpandStar = v.ExpandStar;
            o.ExpandInsert = v.ExpandInsert;
            o.InsertIncludeIdentity = v.InsertIncludeIdentity;
            o.ExpandExec = v.ExpandExec;
            o.JoinConditions = v.JoinConditions;
            o.CrossDatabase = v.CrossDatabase;
            if (v.UsageRanking) o.Usage = usage;
            if (v.SnippetsEnabled && snippets != null)
            {
                o.Snippets = snippets;
                o.SnippetVariable = snippetVariable;
            }

            if (errorSink != null) o.ErrorSink = errorSink;
            return o;
        }

        /// <summary>Metadata connection filter built from the include/exclude lists.</summary>
        public ConnectionFilter ToConnectionFilter()
        {
            return new ConnectionFilter(Split(ServerInclude), Split(ServerExclude), Split(DatabaseInclude), Split(DatabaseExclude));
        }

        /// <summary>Alias prefixes from a ';', ',' or newline separated list: trimmed, empty and duplicate entries dropped.</summary>
        public static List<string> ParsePrefixes(string? text)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(text)) return list;
            foreach (string raw in text!.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = raw.Trim();
                if (s.Length == 0 || s.IndexOf('=') >= 0 || ContainsWhitespace(s)) continue;
                bool dup = false;
                for (int i = 0; i < list.Count; i++) if (string.Equals(list[i], s, StringComparison.OrdinalIgnoreCase)) { dup = true; break; }
                if (!dup) list.Add(s);
            }

            return list;
        }

        /// <summary>
        /// Parses <c>schema.name=alias;name=alias</c>. An entry needs a key of one or two non-empty dot-separated parts and an alias of
        /// letters, digits and underscores; anything else is dropped. Keys compare OrdinalIgnoreCase, the last duplicate wins.
        /// </summary>
        public static Dictionary<string, string> ParseCustomAliases(string? text)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(text)) return map;
            foreach (string raw in text!.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string key = raw.Substring(0, eq).Trim();
                string alias = raw.Substring(eq + 1).Trim();
                if (!IsValidAlias(alias) || !IsValidKey(key)) continue;
                map[key] = alias;
            }

            return map;
        }

        private static string FormatAliases(Dictionary<string, string> map)
        {
            var keys = new List<string>(map.Keys);
            keys.Sort(StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            foreach (string k in keys)
            {
                if (sb.Length > 0) sb.Append(';');
                sb.Append(k).Append('=').Append(map[k]);
            }

            return sb.ToString();
        }

        private static bool IsValidAlias(string alias)
        {
            if (alias.Length == 0) return false;
            for (int i = 0; i < alias.Length; i++)
            {
                char c = alias[i];
                if (!(char.IsLetterOrDigit(c) || c == '_')) return false;
            }

            return true;
        }

        private static bool IsValidKey(string key)
        {
            if (key.Length == 0 || ContainsWhitespaceEdge(key)) return false;
            int dot = key.IndexOf('.');
            if (dot < 0) return true;
            return dot > 0 && dot < key.Length - 1 && key.IndexOf('.', dot + 1) < 0;
        }

        private static bool ContainsWhitespaceEdge(string s) => char.IsWhiteSpace(s[0]) || char.IsWhiteSpace(s[s.Length - 1]);

        private static bool ContainsWhitespace(string s)
        {
            for (int i = 0; i < s.Length; i++) if (char.IsWhiteSpace(s[i])) return true;
            return false;
        }

        private IntelisOptions Copy() => (IntelisOptions)MemberwiseClone();

        private static readonly char[] ListSeparators = { ';', ',', '\r', '\n' };

        private static string BuildDefaultUserFolder()
        {
            try
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return string.IsNullOrEmpty(local) ? string.Empty : Path.Combine(local, "SsmsIntelis", "Snippets");
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static IEnumerable<string> Split(string s)
        {
            return s.Split(ListSeparators, StringSplitOptions.RemoveEmptyEntries);
        }
    }
}
