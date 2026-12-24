using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SsmsIntelis.CatalogGen
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            var servers = new List<string>();
            string input = Path.Combine("tools", "CatalogGen", "input");
            string output = Path.Combine("src", "SsmsIntelis.Core", "Catalog", "BuiltinCatalog.txt");
            string report = Path.Combine("artifacts", "catalog", "report.txt");

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string? next = i + 1 < args.Length ? args[i + 1] : null;
                if (next == null)
                {
                    Console.Error.WriteLine("Missing value for " + a);
                    return 2;
                }

                switch (a)
                {
                    case "--server": servers.Add(next); break;
                    case "--input": input = next; break;
                    case "--out": output = next; break;
                    case "--report": report = next; break;
                    default:
                        Console.Error.WriteLine("Unknown argument " + a);
                        return 2;
                }

                i++;
            }

            if (servers.Count == 0)
            {
                Console.Error.WriteLine("At least one --server is required.");
                return 2;
            }

            try
            {
                List<FunctionInput> functions = InputFiles.ParseFunctions(File.ReadAllLines(Path.Combine(input, "functions.tsv"), Encoding.UTF8));
                List<string> sysVars = InputFiles.ParseSysVars(File.ReadAllLines(Path.Combine(input, "sysvars.txt"), Encoding.UTF8));
                Dictionary<string, string> typeFlags = InputFiles.ParseTypeFlags(File.ReadAllLines(Path.Combine(input, "type-flags.tsv"), Encoding.UTF8));

                var snaps = new List<ServerSnapshot>();
                foreach (string server in servers)
                {
                    Console.WriteLine("Reading " + server + " ...");
                    ServerSnapshot snap = await ServerReader.ReadAsync(server, functions, CancellationToken.None).ConfigureAwait(false);
                    Console.WriteLine("  version " + snap.ProductVersion);
                    snaps.Add(snap);
                }

                CatalogData data = CatalogUnion.Merge(snaps, functions, sysVars, typeFlags);
                WriteFile(output, CatalogWriter.Write(data));
                string reportText = CatalogWriter.WriteReport(data);
                WriteFile(report, reportText);
                Console.WriteLine(reportText);
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
        }

        private static void WriteFile(string path, string text)
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
