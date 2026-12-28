using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio.Shell;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Options
{
    /// <summary>
    /// Tools > Options > SSMSIntellis > General. A plain DialogPage: values persist in this page's own settings key
    /// only (DialogPage storage under our package); SSMS and other extensions' settings are never read or written.
    /// On 22.6+ (Unified Settings) the page is shown through the legacy-page host of the new Options dialog.
    /// </summary>
    [Guid("5c1d7a3e-2f4b-4c8e-9a61-7b3e0d2f9c45")]
    [ComVisible(true)]
    public sealed class GeneralOptionsPage : DialogPage
    {
        private const string Behavior = "Behavior";
        private const string Connections = "Connections (applied after restart)";
        private const string Diagnostics = "Diagnostics";
        private const string Expansions = "Expansions";
        private const string Snippets = "Snippets";
        private const string CrossDb = "Cross-database";

        [Category(Behavior), DisplayName("Enable suggestions"), Description("Master switch (also Tools > SSMSIntellis > Enable suggestions, Ctrl+Shift+Alt+E). Off = SSMS's own IntelliSense works untouched.")]
        public bool Enabled { get; set; } = true;

        [Category(Behavior), DisplayName("Commit keys"), Description("Keys that insert the selected item.")]
        public CommitKeys CommitKeys { get; set; } = CommitKeys.TabAndEnter;

        [Category(Behavior), DisplayName("Commit on space"), Description("Space also inserts the selected item.")]
        public bool CommitOnSpace { get; set; }

        [Category(Behavior), DisplayName("Maximum items"), Description("Maximum rows per list (1 to 5000).")]
        public int MaxItems { get; set; } = 500;

        [Category(Behavior), DisplayName("Auto-show delay (ms)"), Description("Delay before the list opens while typing (0 to 1000).")]
        public int AutoShowDelayMs { get; set; }

        [Category(Behavior), DisplayName("Rank most picked first"), Description("Objects and columns you pick often from the list are shown first (per server and database). Older picks count less over time.")]
        public bool UsageRanking { get; set; } = true;

        [Category(Behavior), DisplayName("Uppercase keywords"), Description("Typing a space, (, ;, , or ) after a reserved keyword makes it upper case.")]
        public bool UppercaseKeywords { get; set; } = true;

        [Category(Connections), DisplayName("Server include"), Description("Load metadata only for these servers (patterns separated by ';'). Empty = all.")]
        public string ServerInclude { get; set; } = string.Empty;

        [Category(Connections), DisplayName("Server exclude"), Description("Never load metadata for these servers (patterns separated by ';').")]
        public string ServerExclude { get; set; } = string.Empty;

        [Category(Connections), DisplayName("Database include"), Description("Load metadata only for these databases (patterns separated by ';'). Empty = all.")]
        public string DatabaseInclude { get; set; } = string.Empty;

        [Category(Connections), DisplayName("Database exclude"), Description("Never load metadata for these databases (patterns separated by ';').")]
        public string DatabaseExclude { get; set; } = string.Empty;

        [Category(Expansions), DisplayName("Add table aliases"), Description("Append an alias after a table, view or synonym in FROM/JOIN (e.g. SalesOrderHeader soh).")]
        public bool AliasEnabled { get; set; } = true;

        [Category(Expansions), DisplayName("Alias with AS"), Description("Write AS before the alias.")]
        public bool AliasIncludeAs { get; set; }

        [Category(Expansions), DisplayName("Alias case"), Description("Letter case of generated aliases: Lower (soh) or Upper (SOH). Custom aliases are used as typed.")]
        public AliasCase AliasCase { get; set; } = AliasCase.Lower;

        [Category(Expansions), DisplayName("Alias schema prefix"), Description("Start the alias with the schema's first letter: Approved.[PaymentGroup.Item] APGI, MiddleLayer.[PaymentGroup.Item] MPGI. Not used for dbo.")]
        public bool AliasSchemaPrefix { get; set; } = true;

        [Category(Expansions), DisplayName("Alias ignore prefixes"), Description("Name prefixes skipped when building an alias, separated by ';' (default tbl;vw).")]
        public string AliasIgnorePrefixes { get; set; } = IntelisOptions.DefaultAliasIgnorePrefixes;

        [Category(Expansions), DisplayName("Custom aliases"), Description("Fixed aliases: schema.name=alias;name=alias. Invalid entries are ignored.")]
        public string CustomAliases { get; set; } = string.Empty;

        [Category(Expansions), DisplayName("Qualify columns"), Description("When suggested columns carry their table alias: Never, WhenAmbiguous or Always.")]
        public ColumnQualification QualifyColumns { get; set; } = ColumnQualification.WhenAmbiguous;

        [Category(Expansions), DisplayName("Add function parentheses"), Description("Insert () after a function name with the caret inside.")]
        public bool AddFunctionParentheses { get; set; } = true;

        [Category(Expansions), DisplayName("Expand *"), Description("After SELECT * offer the column list (Tab inserts it; Enter never does).")]
        public bool ExpandStar { get; set; } = true;

        [Category(Expansions), DisplayName("Expand INSERT"), Description("INSERT INTO table + Tab writes the column list and VALUES placeholders.")]
        public bool ExpandInsert { get; set; } = true;

        [Category(Expansions), DisplayName("INSERT includes identity"), Description("Include identity columns in the INSERT expansion.")]
        public bool InsertIncludeIdentity { get; set; }

        [Category(Expansions), DisplayName("Expand EXEC"), Description("EXEC procedure + Tab writes its parameters with placeholders.")]
        public bool ExpandExec { get; set; } = true;

        [Category(Expansions), DisplayName("Join conditions"), Description("Sources for JOIN ... ON suggestions: ForeignKeys, SameNamePk, NamePattern (comma separated), All or None.")]
        public JoinRules JoinConditions { get; set; } = JoinRules.All;

        [Category(Snippets), DisplayName("Enable snippets"), Description("Offer snippets (e.g. ssf + Tab = SELECT * FROM). Tab inserts a snippet; Enter never does.")]
        public bool SnippetsEnabled { get; set; } = true;

        [Category(Snippets), DisplayName("User snippet folder"), Description("Folder with your *.json snippet files. Empty = %LOCALAPPDATA%\\SsmsIntelis\\Snippets. Never created by SSMSIntellis.")]
        public string UserSnippetFolder { get; set; } = string.Empty;

        [Category(Snippets), DisplayName("Team snippet folder"), Description("Shared folder with *.json snippet files (user snippets win on the same name). Empty = none.")]
        public string TeamSnippetFolder { get; set; } = string.Empty;

        [Category(CrossDb), DisplayName("Cross-database names"), Description("Offer schemas, objects and columns of other databases on the same server (OtherDb.schema.object).")]
        public bool CrossDatabase { get; set; } = true;

        [Category(Connections), DisplayName("Referenced databases kept"), Description("Other databases kept loaded per server and login (1 to 32).")]
        public int MaxReferencedDatabases { get; set; } = 8;

        [Category(Diagnostics), DisplayName("File log"), Description("Write the diagnostics log to %LOCALAPPDATA%\\SsmsIntelis.")]
        public bool FileLog { get; set; }

        /// <summary>The page values as validated options.</summary>
        public IntelisOptions ToOptions() =>
            new IntelisOptions(Enabled, AutoShowDelayMs, CommitKeys, CommitOnSpace, MaxItems, ServerInclude, ServerExclude,
                DatabaseInclude, DatabaseExclude, FileLog,
                aliasEnabled: AliasEnabled, aliasIncludeAs: AliasIncludeAs, aliasIgnorePrefixes: AliasIgnorePrefixes ?? string.Empty,
                customAliases: CustomAliases, qualifyColumns: QualifyColumns, addFunctionParentheses: AddFunctionParentheses,
                expandStar: ExpandStar, expandInsert: ExpandInsert, insertIncludeIdentity: InsertIncludeIdentity, expandExec: ExpandExec,
                joinConditions: JoinConditions, crossDatabase: CrossDatabase, snippetsEnabled: SnippetsEnabled,
                userSnippetFolder: UserSnippetFolder, teamSnippetFolder: TeamSnippetFolder,
                maxReferencedDatabases: MaxReferencedDatabases, aliasCase: AliasCase, usageRanking: UsageRanking, uppercaseKeywords: UppercaseKeywords, aliasSchemaPrefix: AliasSchemaPrefix).Validate();

        protected override void OnApply(PageApplyEventArgs e)
        {
            base.OnApply(e);
            try
            {
                if (e.ApplyBehavior == ApplyKind.Apply) IntelisRuntime.SetOptions(ToOptions());
            }
            catch (Exception ex)
            {
                Log.Error("GeneralOptionsPage.OnApply", ex);
            }
        }
    }
}
