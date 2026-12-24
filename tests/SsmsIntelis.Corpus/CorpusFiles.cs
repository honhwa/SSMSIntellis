using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SsmsIntelis.Corpus
{
    /// <summary>Locates the repo scripts and the optional local system-module corpus.</summary>
    internal static class CorpusFiles
    {
        /// <summary>Message shown when the system corpus is absent (tests are skipped).</summary>
        public const string SystemCorpusMissing =
            "artifacts/corpus not found: run tools/CorpusDump/Export-SystemModules.ps1 to create the local system-module corpus (never committed, D-019.8).";

        /// <summary>Repo root (folder containing SsmsIntelis.sln), or null.</summary>
        public static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "SsmsIntelis.sln"))) return dir.FullName;
                dir = dir.Parent;
            }
            return null;
        }

        /// <summary>Handwritten scripts copied next to the test assembly.</summary>
        public static IReadOnlyList<string> RepoScripts()
        {
            string dir = Path.Combine(AppContext.BaseDirectory, "Scripts");
            if (!Directory.Exists(dir)) return new string[0];
            return Directory.GetFiles(dir, "*.sql", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }

        /// <summary>artifacts/corpus folder, or null when it does not exist or holds no .sql file.</summary>
        public static string SystemCorpusDir()
        {
            string root = RepoRoot();
            if (root == null) return null;
            string dir = Path.Combine(root, "artifacts", "corpus");
            if (!Directory.Exists(dir)) return null;
            return Directory.EnumerateFiles(dir, "*.sql", SearchOption.AllDirectories).Any() ? dir : null;
        }

        /// <summary>All .sql files below artifacts/corpus (empty when absent).</summary>
        public static IReadOnlyList<string> SystemScripts()
        {
            string dir = SystemCorpusDir();
            if (dir == null) return new string[0];
            return Directory.GetFiles(dir, "*.sql", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        }
    }
}
