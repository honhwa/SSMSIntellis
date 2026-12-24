using SsmsIntelis.Core.Catalog;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Parent is the pool index of a trigger's parent name, -1 when none.</summary>
    internal struct ObjRec { public int Id, Schema, Name, Syn, Parent; public ushort Kind; }

    internal struct ColRec { public int Name, Type, Ordinal; public ushort Flags; }

    internal struct ParRec { public int Name, Type, Ordinal; public byte Bits; }

    internal struct FkRec { public int Name, From, To, FromStart, FromCount, ToStart, ToCount; }

    /// <summary>Raw, pool-indexed arrays shared by the builder, the snapshot and the disk cache.</summary>
    internal sealed class SnapshotData
    {
        public string[] Pool = new string[0];
        public int DbName, DefaultSchema, ServerName, ServerMajor, ServerEdition;
        public int[] Databases = new int[0];
        public int[] Schemas = new int[0];
        public ObjRec[] Objects = new ObjRec[0];
        public int[] ColStart = new int[1];
        public ColRec[] Cols = new ColRec[0];
        public int[] ParStart = new int[1];
        public ParRec[] Pars = new ParRec[0];
        public FkRec[] Fks = new FkRec[0];
        public int[] FkCols = new int[0];
        public ChangeStamp Stamp;

        /// <summary>Structural check used on untrusted (disk) data: every index must be in range.</summary>
        public bool IsValid()
        {
            int p = Pool.Length;
            if (!In(DbName, p) || !In(DefaultSchema, p) || !In(ServerName, p)) return false;
            foreach (int i in Databases) if (!In(i, p)) return false;
            foreach (int i in Schemas) if (!In(i, p)) return false;
            foreach (int i in FkCols) if (!In(i, p)) return false;
            int n = Objects.Length;
            if (ColStart.Length != n + 1 || ParStart.Length != n + 1) return false;
            if (!Csr(ColStart, Cols.Length) || !Csr(ParStart, Pars.Length)) return false;
            foreach (var o in Objects) if (!In(o.Schema, p) || !In(o.Name, p) || (o.Parent != -1 && !In(o.Parent, p))) return false;
            foreach (var c in Cols) if (!In(c.Name, p) || !In(c.Type, p)) return false;
            foreach (var c in Pars) if (!In(c.Name, p) || !In(c.Type, p)) return false;
            foreach (var f in Fks)
            {
                if (!In(f.Name, p)) return false;
                if (f.FromStart < 0 || f.FromCount < 0 || (long)f.FromStart + f.FromCount > FkCols.Length) return false;
                if (f.ToStart < 0 || f.ToCount < 0 || (long)f.ToStart + f.ToCount > FkCols.Length) return false;
            }
            return true;
        }

        private static bool In(int i, int n) => i >= 0 && i < n;

        private static bool Csr(int[] start, int total)
        {
            if (start[0] != 0 || start[start.Length - 1] != total) return false;
            for (int i = 1; i < start.Length; i++) if (start[i] < start[i - 1]) return false;
            return true;
        }
    }
}
