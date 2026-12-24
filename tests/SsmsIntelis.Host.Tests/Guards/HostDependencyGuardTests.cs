using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace SsmsIntelis.Host.Tests.Guards
{
    public class HostDependencyGuardTests
    {
        private static readonly Regex Forbidden = new Regex(
            @"(Microsoft\.VisualStudio\.|Microsoft\.SqlServer\.|SqlWorkbench\.|EnvDTE)", RegexOptions.CultureInvariant);

        private static string RepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "SsmsIntelis.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return dir.FullName;
        }

        private static bool HasForbiddenReference(string projectText) => Forbidden.IsMatch(projectText);

        [Fact]
        public void Host_project_is_wired_to_the_engine_guard_and_has_no_host_references()
        {
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "SsmsIntelis.Host", "SsmsIntelis.Host.csproj"));
            Assert.Contains("eng\\Engine.targets", csproj);
            Assert.Contains("eng\\Engine.props", csproj);
            Assert.False(HasForbiddenReference(csproj));
            Assert.DoesNotContain("Microsoft.Data.SqlClient", csproj);
        }

        [Theory]
        [InlineData("Microsoft.VisualStudio.Language")]
        [InlineData("Microsoft.SqlServer.Smo")]
        [InlineData("SqlWorkbench.Interfaces")]
        [InlineData("EnvDTE80")]
        public void Guard_detects_a_forbidden_reference_added_to_a_fixture(string name)
        {
            string csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "SsmsIntelis.Host", "SsmsIntelis.Host.csproj"));
            string tampered = csproj.Replace("</Project>", "<ItemGroup><PackageReference Include=\"" + name + "\" Version=\"1.0\" /></ItemGroup></Project>");
            Assert.True(HasForbiddenReference(tampered));
        }

        [Fact]
        public void SqlClient_is_not_used_anywhere_in_Host_sources()
        {
            string src = Path.Combine(RepoRoot(), "src", "SsmsIntelis.Host");
            int scanned = 0;
            foreach (string file in Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories))
            {
                string rel = file.Substring(src.Length + 1);
                if (rel.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                    rel.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)) continue;
                scanned++;
                string text = File.ReadAllText(file);
                Assert.False(text.Contains("Microsoft.Data.SqlClient"), "SqlClient used in Host: " + rel);
                Assert.False(HasForbiddenReference(text), "host assembly namespace used in Host: " + rel);
            }
            Assert.True(scanned > 0);
        }
    }
}
