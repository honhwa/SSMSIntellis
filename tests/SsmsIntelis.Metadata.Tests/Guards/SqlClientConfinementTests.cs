using System;
using System.IO;
using Xunit;

namespace SsmsIntelis.Metadata.Tests.Guards
{
    public class SqlClientConfinementTests
    {
        internal static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SsmsIntelis.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }

        [Fact]
        public void SqlClient_is_referenced_only_under_Loading()
        {
            string src = Path.Combine(RepoRoot(), "src", "SsmsIntelis.Metadata");
            string loading = Path.Combine(src, "Loading") + Path.DirectorySeparatorChar;
            int scanned = 0;
            foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(src.Length + 1);
                if (rel.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    rel.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
                scanned++;
                if (file.StartsWith(loading, StringComparison.OrdinalIgnoreCase)) continue;
                Assert.False(File.ReadAllText(file).Contains("Microsoft.Data.SqlClient"), "SqlClient used outside Loading/: " + rel);
            }
            Assert.True(scanned > 0);
        }

        [Fact]
        public void Metadata_has_no_host_assembly_references()
        {
            // The build-time guard (SSMSI001) fails the build on VS/SSMS/SMO references; this checks the project file stays wired to it.
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "SsmsIntelis.Metadata", "SsmsIntelis.Metadata.csproj"));
            Assert.Contains("eng\\Engine.targets", csproj);
            Assert.DoesNotContain("Microsoft.VisualStudio", csproj);
            Assert.DoesNotContain("Microsoft.SqlServer.", csproj);
        }
    }
}
