using System;
using System.Collections.Generic;
using System.IO;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Reads the CAT-001 input files.</summary>
    internal static class InputFiles
    {
        public static List<FunctionInput> ParseFunctions(IEnumerable<string> lines)
        {
            var list = new List<FunctionInput>();
            bool first = true;
            foreach (string line in lines)
            {
                if (first)
                {
                    first = false;
                    if (line.StartsWith("NAME", StringComparison.Ordinal))
                    {
                        continue;
                    }
                }

                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] f = line.Split('\t');
                if (f.Length < 2 || f[0].Length == 0 || f[1].Length != 1)
                {
                    throw new InvalidDataException("Bad functions.tsv row: " + line);
                }

                bool noParens = f.Length > 2 && Array.IndexOf(f[2].Split(','), "noparens") >= 0;
                list.Add(new FunctionInput(f[0], f[1][0], noParens));
            }

            return list;
        }

        public static List<string> ParseSysVars(IEnumerable<string> lines)
        {
            var list = new List<string>();
            foreach (string line in lines)
            {
                string t = line.Trim();
                if (t.Length > 0 && t[0] != '#')
                {
                    list.Add(t);
                }
            }

            return list;
        }

        public static Dictionary<string, string> ParseTypeFlags(IEnumerable<string> lines)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            bool first = true;
            foreach (string line in lines)
            {
                if (first)
                {
                    first = false;
                    if (line.StartsWith("NAME", StringComparison.Ordinal))
                    {
                        continue;
                    }
                }

                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }

                string[] f = line.Split('\t');
                map[f[0]] = f.Length > 1 ? f[1].Trim() : string.Empty;
            }

            return map;
        }
    }
}
