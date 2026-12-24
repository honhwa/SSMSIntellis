using System;
using System.Collections.Generic;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Merges per-server snapshots into one catalog (builtin-catalog.md section 4: union, SINCE, highest-server columns).</summary>
    internal static class CatalogUnion
    {
        public static CatalogData Merge(
            IReadOnlyList<ServerSnapshot> servers,
            IReadOnlyList<FunctionInput> functions,
            IReadOnlyList<string> sysVars,
            IReadOnlyDictionary<string, string> typeFlags)
        {
            var data = new CatalogData();
            if (servers.Count == 0)
            {
                return data;
            }

            var ordered = new List<ServerSnapshot>(servers);
            ordered.Sort((a, b) =>
            {
                int c = a.Major.CompareTo(b.Major);
                return c != 0 ? c : string.CompareOrdinal(a.ProductVersion, b.ProductVersion);
            });

            foreach (ServerSnapshot s in ordered)
            {
                data.Servers.Add(s.ShortVersion());
            }

            data.HighestMajor = ordered[ordered.Count - 1].Major;
            data.SysVars.AddRange(sysVars);

            foreach (FunctionInput f in functions)
            {
                int since = int.MaxValue;
                bool p102 = false;
                foreach (ServerSnapshot s in ordered)
                {
                    if (!s.Probes.TryGetValue(f.Name, out ProbeResult r))
                    {
                        continue;
                    }

                    p102 |= r.Probe102;
                    if (r.Present && s.Major < since)
                    {
                        since = s.Major;
                    }
                }

                bool absent = since == int.MaxValue;
                data.Functions.Add(new FunctionRow(f.Name, f.Category, absent ? 0 : since, f.NoParens, p102, absent));
            }

            var typeSince = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (ServerSnapshot s in ordered)
            {
                foreach (string t in s.Types)
                {
                    if (!typeSince.ContainsKey(t))
                    {
                        typeSince.Add(t, s.Major);
                    }
                }
            }

            foreach (KeyValuePair<string, int> kv in typeSince)
            {
                typeFlags.TryGetValue(kv.Key, out string? flags);
                data.Types.Add(new TypeRow(kv.Key, kv.Value, flags ?? string.Empty));
            }

            // Objects: since = lowest major; columns/params from the highest server that has the object.
            var objSince = new Dictionary<string, int>(StringComparer.Ordinal);
            var objHighest = new Dictionary<string, int>(StringComparer.Ordinal);
            var objInfo = new Dictionary<string, SysObject>(StringComparer.Ordinal);
            for (int i = 0; i < ordered.Count; i++)
            {
                foreach (SysObject o in ordered[i].Objects)
                {
                    string key = o.Schema + "\t" + o.Name;
                    if (!objSince.ContainsKey(key))
                    {
                        objSince.Add(key, ordered[i].Major);
                        objInfo.Add(key, o);
                    }

                    objHighest[key] = i;
                }
            }

            foreach (KeyValuePair<string, int> kv in objSince)
            {
                SysObject o = objInfo[kv.Key];
                data.Objects.Add(new ObjectRow(o.Schema, o.Name, o.Type, kv.Value));
            }

            for (int i = 0; i < ordered.Count; i++)
            {
                foreach (SysColumn c in ordered[i].Columns)
                {
                    if (objHighest.TryGetValue(c.Schema + "\t" + c.Object, out int h) && h == i)
                    {
                        data.Columns.Add(c);
                    }
                }

                foreach (SysParam p in ordered[i].Parameters)
                {
                    if (objHighest.TryGetValue(p.Schema + "\t" + p.Object, out int h) && h == i)
                    {
                        data.Parameters.Add(p);
                    }
                }
            }

            return data;
        }
    }
}
