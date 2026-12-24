using System;
using System.Globalization;

namespace SsmsIntelis.Host.Snippets
{
    /// <summary>Snippet variable provider (phase4 §5): DATE, TIME, USER, MACHINE, DBNAME. Pure, no I/O.</summary>
    public static class SnippetVariables
    {
        /// <summary>Builds a resolver; unknown names give "".</summary>
        /// <param name="databaseName">The frame's current database (null/empty gives "").</param>
        /// <param name="now">Clock; default <see cref="DateTime.Now"/>.</param>
        /// <param name="userName">User name; default <see cref="Environment.UserName"/>.</param>
        /// <param name="machineName">Machine name; default <see cref="Environment.MachineName"/>.</param>
        public static Func<string, string> Create(string? databaseName, Func<DateTime>? now = null, string? userName = null, string? machineName = null)
        {
            return name =>
            {
                try
                {
                    switch (name)
                    {
                        case "DATE": return (now != null ? now() : DateTime.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                        case "TIME": return (now != null ? now() : DateTime.Now).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
                        case "USER": return userName ?? Environment.UserName;
                        case "MACHINE": return machineName ?? Environment.MachineName;
                        case "DBNAME": return databaseName ?? string.Empty;
                        default: return string.Empty;
                    }
                }
                catch (Exception)
                {
                    return string.Empty;
                }
            };
        }
    }
}
