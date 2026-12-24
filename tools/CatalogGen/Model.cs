using System;
using System.Collections.Generic;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>How a function is probed.</summary>
    public enum ProbeKind
    {
        Scalar,
        Rowset,
        NoParens,
    }

    /// <summary>Outcome of one probe on one server.</summary>
    internal readonly struct ProbeResult : IEquatable<ProbeResult>
    {
        public ProbeResult(bool present, bool probe102)
        {
            Present = present;
            Probe102 = probe102;
        }

        public bool Present { get; }

        /// <summary>The result was a syntax error (102/156) which could hide absence.</summary>
        public bool Probe102 { get; }

        public bool Equals(ProbeResult other) => Present == other.Present && Probe102 == other.Probe102;

        public override bool Equals(object? obj) => obj is ProbeResult r && Equals(r);

        public override int GetHashCode() => (Present ? 1 : 0) | (Probe102 ? 2 : 0);
    }

    /// <summary>A function from functions.tsv.</summary>
    internal sealed class FunctionInput
    {
        public FunctionInput(string name, char category, bool noParens)
        {
            Name = name;
            Category = category;
            NoParens = noParens;
        }

        public string Name { get; }

        public char Category { get; }

        public bool NoParens { get; }

        public ProbeKind Kind => NoParens ? ProbeKind.NoParens : Category == 'R' ? ProbeKind.Rowset : ProbeKind.Scalar;
    }

    internal sealed class SysObject
    {
        public SysObject(string schema, string name, string type)
        {
            Schema = schema;
            Name = name;
            Type = type;
        }

        public string Schema { get; }

        public string Name { get; }

        public string Type { get; }
    }

    internal sealed class SysColumn
    {
        public SysColumn(string schema, string obj, int ordinal, string name, string type)
        {
            Schema = schema;
            Object = obj;
            Ordinal = ordinal;
            Name = name;
            Type = type;
        }

        public string Schema { get; }

        public string Object { get; }

        public int Ordinal { get; }

        public string Name { get; }

        public string Type { get; }
    }

    internal sealed class SysParam
    {
        public SysParam(string schema, string obj, int ordinal, string name, string type, bool output)
        {
            Schema = schema;
            Object = obj;
            Ordinal = ordinal;
            Name = name;
            Type = type;
            Output = output;
        }

        public string Schema { get; }

        public string Object { get; }

        public int Ordinal { get; }

        public string Name { get; }

        public string Type { get; }

        public bool Output { get; }
    }

    /// <summary>Everything read from one server.</summary>
    internal sealed class ServerSnapshot
    {
        public ServerSnapshot(string displayName, string productVersion)
        {
            DisplayName = displayName;
            ProductVersion = productVersion;
            Major = ParseMajor(productVersion);
        }

        public string DisplayName { get; }

        /// <summary>Full product version, e.g. 16.0.4236.2.</summary>
        public string ProductVersion { get; }

        public int Major { get; }

        public Dictionary<string, ProbeResult> Probes { get; } = new Dictionary<string, ProbeResult>(StringComparer.Ordinal);

        public List<string> Types { get; } = new List<string>();

        public List<SysObject> Objects { get; } = new List<SysObject>();

        public List<SysColumn> Columns { get; } = new List<SysColumn>();

        public List<SysParam> Parameters { get; } = new List<SysParam>();

        /// <summary>First number of a version string; 0 when unparsable.</summary>
        public static int ParseMajor(string version)
        {
            int i = 0;
            int v = 0;
            while (i < version.Length && version[i] >= '0' && version[i] <= '9')
            {
                v = (v * 10) + (version[i] - '0');
                i++;
            }

            return v;
        }

        /// <summary>major.minor.build (first three parts).</summary>
        public string ShortVersion()
        {
            string[] parts = ProductVersion.Split('.');
            return string.Join(".", parts, 0, Math.Min(3, parts.Length));
        }
    }

    internal sealed class FunctionRow
    {
        public FunctionRow(string name, char category, int since, bool noParens, bool probe102, bool absent)
        {
            Name = name;
            Category = category;
            Since = since;
            NoParens = noParens;
            Probe102 = probe102;
            Absent = absent;
        }

        public string Name { get; }

        public char Category { get; }

        /// <summary>Major version, 0 for unknown ("?").</summary>
        public int Since { get; }

        public bool NoParens { get; }

        public bool Probe102 { get; }

        public bool Absent { get; }
    }

    internal sealed class TypeRow
    {
        public TypeRow(string name, int since, string flags)
        {
            Name = name;
            Since = since;
            Flags = flags;
        }

        public string Name { get; }

        public int Since { get; }

        /// <summary>Comma list from len,max,prec,scale (or empty).</summary>
        public string Flags { get; }
    }

    internal sealed class ObjectRow
    {
        public ObjectRow(string schema, string name, string type, int since)
        {
            Schema = schema;
            Name = name;
            Type = type;
            Since = since;
        }

        public string Schema { get; }

        public string Name { get; }

        public string Type { get; }

        public int Since { get; }
    }

    /// <summary>Merged, ready-to-write data.</summary>
    internal sealed class CatalogData
    {
        public List<string> Servers { get; } = new List<string>();

        public List<FunctionRow> Functions { get; } = new List<FunctionRow>();

        public List<TypeRow> Types { get; } = new List<TypeRow>();

        public List<string> SysVars { get; } = new List<string>();

        public List<ObjectRow> Objects { get; } = new List<ObjectRow>();

        public List<SysColumn> Columns { get; } = new List<SysColumn>();

        public List<SysParam> Parameters { get; } = new List<SysParam>();

        /// <summary>Highest server major used (for the report "only on N" list).</summary>
        public int HighestMajor { get; set; }
    }
}
