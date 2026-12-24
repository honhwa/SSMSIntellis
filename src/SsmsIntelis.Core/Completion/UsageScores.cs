using System;

namespace SsmsIntelis.Core.Completion
{
    /// <summary>
    /// Source of "most picked first" usage levels. Set on <see cref="CompletionOptions.Usage"/>; null means the feature is off and
    /// the ranking is exactly the plain one. Implementations must be thread-safe and allocation-free on the lookup methods.
    /// </summary>
    public interface IUsageScores
    {
        /// <summary>The usage of one database of the connected server (never null; return an empty instance when nothing was picked).</summary>
        /// <param name="databaseName">Database name (OrdinalIgnoreCase).</param>
        IDatabaseUsage ForDatabase(string databaseName);
    }

    /// <summary>Immutable usage snapshot of one database. Levels run from 0 (never picked) to <see cref="UsageBoost.MaxLevel"/>.</summary>
    public interface IDatabaseUsage
    {
        /// <summary>Number of used objects and columns together; 0 means no lookup can succeed.</summary>
        int Count { get; }

        /// <summary>Number of used objects (tables, views, synonyms, procedures, functions).</summary>
        int ObjectCount { get; }

        /// <summary>Level of an object (OrdinalIgnoreCase), 0 when never picked. Must not allocate.</summary>
        int ObjectLevel(string schema, string name);

        /// <summary>Level of a column (OrdinalIgnoreCase), 0 when never picked. Must not allocate.</summary>
        int ColumnLevel(string schema, string table, string column);

        /// <summary>Reads used object <paramref name="index"/> (0 to <see cref="ObjectCount"/> - 1), any order.</summary>
        void GetObject(int index, out string schema, out string name, out int level);
    }

    /// <summary>What a picked item is, for usage counting.</summary>
    public enum UsageGroup : byte
    {
        /// <summary>A table, view, synonym, procedure or function.</summary>
        Object = 1,
        /// <summary>A column of a catalog object.</summary>
        Column = 2,
    }

    /// <summary>Identity of a countable item (see <see cref="CompletionItem.TryGetUsage"/>).</summary>
    public readonly struct UsageRef
    {
        /// <summary>Creates a reference.</summary>
        public UsageRef(UsageGroup group, string database, string schema, string name, string? column)
        {
            Group = group;
            Database = database;
            Schema = schema;
            Name = name;
            Column = column;
        }

        /// <summary>Object or column.</summary>
        public UsageGroup Group { get; }

        /// <summary>Database the object lives in (the current database, or the other database for cross-database names).</summary>
        public string Database { get; }

        /// <summary>Schema of the object (for a column: of its table).</summary>
        public string Schema { get; }

        /// <summary>Object name (for a column: the table name).</summary>
        public string Name { get; }

        /// <summary>Column name; null for objects.</summary>
        public string? Column { get; }
    }

    /// <summary>
    /// Scale of the usage bonus. A used item gains <see cref="Bonus"/> on its score (match + weight + bonus):
    /// <list type="bullet">
    /// <item>Typed filter: 201 to 400. Two items of the same kind and different match quality keep their order: the smallest gap between two
    /// adjacent match kinds is 1000 - 200 (length) - 256 (word start) = 544, more than the maximum 400. The minimum 201 beats the length
    /// penalty (at most 200), so used items win ties within a match kind.</item>
    /// <item>Empty filter: 2000 + 1000 per level, far above any weight or length difference, so used items come first, by level.</item>
    /// </list>
    /// </summary>
    public static class UsageBoost
    {
        /// <summary>Highest level.</summary>
        public const int MaxLevel = 200;

        /// <summary>Score bonus of a level; 0 for level 0 or below.</summary>
        /// <param name="level">Level, 0 to <see cref="MaxLevel"/>.</param>
        /// <param name="emptyFilter">True when nothing is typed.</param>
        public static int Bonus(int level, bool emptyFilter)
        {
            if (level <= 0) return 0;
            if (level > MaxLevel) level = MaxLevel;
            return emptyFilter ? 2000 + level * 1000 : 200 + level;
        }

        /// <summary>
        /// Lift of a join condition with nothing typed (after ON): above the highest usage bonus, so FK / same-name conditions
        /// stay first even when columns are lifted by "most picked first". 0 for other kinds or a typed filter.
        /// </summary>
        public static int JoinLift(CompletionItemKind kind, bool emptyFilter) =>
            kind == CompletionItemKind.JoinCondition && emptyFilter ? 2000 + (MaxLevel + 1) * 1000 : 0;

        /// <summary>Maps a decayed usage score (about the number of recent picks) to a level, 0 for no usage.</summary>
        public static int LevelOf(double score)
        {
            if (!(score > 0.0)) return 0;
            int level = 1 + (int)(25.0 * Math.Log(1.0 + score, 2.0));
            return level > MaxLevel ? MaxLevel : level;
        }
    }
}
