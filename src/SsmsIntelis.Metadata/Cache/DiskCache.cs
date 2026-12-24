using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Cache
{
    /// <summary>
    /// Binary on-disk cache of <see cref="SchemaSnapshot"/>s, one file per (server, database, principal).
    /// Contains names only, never credentials. Layout: "SIMC" | u16 version | ChangeStamp | string pool | struct arrays | "END!".
    /// Synchronous; callers (META-004) run it off the UI thread.
    /// </summary>
    public sealed class DiskCache
    {
        internal const ushort FormatVersion = 3; // 3: HasDefault now derived from module headers; older caches carry wrong defaults
        internal const int VersionOffset = 4;
        private static readonly byte[] Magic = { (byte)'S', (byte)'I', (byte)'M', (byte)'C' };
        private static readonly byte[] EndMarker = { (byte)'E', (byte)'N', (byte)'D', (byte)'!' };

        private readonly string _root;

        /// <summary>Creates a cache rooted at <paramref name="root"/>.</summary>
        public DiskCache(string root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
        }

        /// <summary>The default root, %LOCALAPPDATA%\SsmsIntelis\cache.</summary>
        public static string DefaultRoot =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SsmsIntelis", "cache");

        /// <summary>File path for a key: hex SHA-256 of "server|database|principal" (upper-invariant).</summary>
        public string GetPath(string server, string database, string principal)
        {
            string key = ((server ?? "") + "|" + (database ?? "") + "|" + (principal ?? "")).ToUpperInvariant();
            byte[] hash;
            using (var sha = SHA256.Create()) hash = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
            var sb = new StringBuilder(hash.Length * 2 + 4);
            foreach (byte b in hash) sb.Append(b.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
            return Path.Combine(_root, sb.Append(".bin").ToString());
        }

        /// <summary>Writes the snapshot atomically (temp file then replace). Returns false on any I/O failure; never throws.</summary>
        public bool Write(string server, string database, string principal, SchemaSnapshot snapshot)
        {
            string? tmp = null;
            try
            {
                string path = GetPath(server, database, principal);
                Directory.CreateDirectory(_root);
                byte[] bytes = Serialize(snapshot);
                tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (File.Exists(path)) File.Replace(tmp, path, null);
                        else File.Move(tmp, path);
                        tmp = null;
                        return true;
                    }
                    catch (IOException) when (attempt < 20)
                    {
                        Thread.Sleep(5); // a reader may hold the file open for an instant
                    }
                    catch (UnauthorizedAccessException) when (attempt < 20)
                    {
                        Thread.Sleep(5);
                    }
                }
            }
            catch (Exception)
            {
                return false;
            }
            finally
            {
                if (tmp != null) { try { File.Delete(tmp); } catch (Exception) { } }
            }
        }

        /// <summary>
        /// Reads a cached snapshot. Returns false when absent or unreadable right now. A corrupt, truncated or foreign-version file
        /// is deleted. Never throws.
        /// </summary>
        public bool TryRead(string server, string database, string principal, out SchemaSnapshot? snapshot)
        {
            snapshot = null;
            string path;
            byte[] bytes;
            try
            {
                path = GetPath(server, database, principal);
                if (!File.Exists(path)) return false;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    bytes = new byte[checked((int)fs.Length)];
                    int off = 0;
                    while (off < bytes.Length)
                    {
                        int r = fs.Read(bytes, off, bytes.Length - off);
                        if (r <= 0) break;
                        off += r;
                    }
                    if (off != bytes.Length) Array.Resize(ref bytes, off);
                }
            }
            catch (Exception)
            {
                return false; // sharing violation, vanished file, permissions: not evidence of corruption
            }

            var s = Deserialize(bytes);
            if (s != null) { snapshot = s; return true; }
            try { File.Delete(path); } catch (Exception) { }
            return false;
        }

        /// <summary>Deletes the cache file of a key, if any.</summary>
        public void Delete(string server, string database, string principal)
        {
            try { File.Delete(GetPath(server, database, principal)); } catch (Exception) { }
        }

        internal static byte[] Serialize(SchemaSnapshot snapshot)
        {
            var d = snapshot.Data;
            var ms = new MemoryStream(64 + d.Cols.Length * 16 + d.Pool.Length * 16);
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write(Magic);
                w.Write(FormatVersion);
                w.Write(d.Stamp.MaxModifyDateTicks);
                w.Write(d.Stamp.ObjectCount);
                w.Write(d.Stamp.ColumnCount);
                w.Write(d.DbName); w.Write(d.DefaultSchema); w.Write(d.ServerName); w.Write(d.ServerMajor); w.Write(d.ServerEdition);
                w.Write(d.Pool.Length);
                foreach (var s in d.Pool) w.Write(s);
                WriteInts(w, d.Databases);
                WriteInts(w, d.Schemas);
                w.Write(d.Objects.Length);
                foreach (var o in d.Objects) { w.Write(o.Id); w.Write(o.Schema); w.Write(o.Name); w.Write(o.Syn); w.Write(o.Kind); w.Write(o.Parent); }
                WriteInts(w, d.ColStart);
                w.Write(d.Cols.Length);
                foreach (var c in d.Cols) { w.Write(c.Name); w.Write(c.Type); w.Write(c.Ordinal); w.Write(c.Flags); }
                WriteInts(w, d.ParStart);
                w.Write(d.Pars.Length);
                foreach (var p in d.Pars) { w.Write(p.Name); w.Write(p.Type); w.Write(p.Ordinal); w.Write(p.Bits); }
                w.Write(d.Fks.Length);
                foreach (var f in d.Fks) { w.Write(f.Name); w.Write(f.From); w.Write(f.To); w.Write(f.FromStart); w.Write(f.FromCount); w.Write(f.ToStart); w.Write(f.ToCount); }
                WriteInts(w, d.FkCols);
                w.Write(EndMarker);
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Returns null on any problem (wrong magic/version, truncation, bad indices).</summary>
        internal static SchemaSnapshot? Deserialize(byte[] bytes)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes, false), Encoding.UTF8))
                {
                    if (bytes.Length < 8) return null;
                    var m = r.ReadBytes(4);
                    for (int i = 0; i < 4; i++) if (m[i] != Magic[i]) return null;
                    if (r.ReadUInt16() != FormatVersion) return null;
                    var d = new SnapshotData();
                    long ticks = r.ReadInt64();
                    int objCount = r.ReadInt32(), colCount = r.ReadInt32();
                    d.Stamp = new ChangeStamp(ticks, objCount, colCount);
                    d.DbName = r.ReadInt32(); d.DefaultSchema = r.ReadInt32(); d.ServerName = r.ReadInt32();
                    d.ServerMajor = r.ReadInt32(); d.ServerEdition = r.ReadInt32();
                    int n = Count(r, bytes, 1);
                    d.Pool = new string[n];
                    for (int i = 0; i < n; i++) d.Pool[i] = r.ReadString();
                    d.Databases = ReadInts(r, bytes);
                    d.Schemas = ReadInts(r, bytes);
                    n = Count(r, bytes, 24);
                    d.Objects = new ObjRec[n];
                    for (int i = 0; i < n; i++)
                        d.Objects[i] = new ObjRec { Id = r.ReadInt32(), Schema = r.ReadInt32(), Name = r.ReadInt32(), Syn = r.ReadInt32(), Kind = r.ReadUInt16(), Parent = r.ReadInt32() };
                    d.ColStart = ReadInts(r, bytes);
                    n = Count(r, bytes, 14);
                    d.Cols = new ColRec[n];
                    for (int i = 0; i < n; i++)
                        d.Cols[i] = new ColRec { Name = r.ReadInt32(), Type = r.ReadInt32(), Ordinal = r.ReadInt32(), Flags = r.ReadUInt16() };
                    d.ParStart = ReadInts(r, bytes);
                    n = Count(r, bytes, 13);
                    d.Pars = new ParRec[n];
                    for (int i = 0; i < n; i++)
                        d.Pars[i] = new ParRec { Name = r.ReadInt32(), Type = r.ReadInt32(), Ordinal = r.ReadInt32(), Bits = r.ReadByte() };
                    n = Count(r, bytes, 28);
                    d.Fks = new FkRec[n];
                    for (int i = 0; i < n; i++)
                        d.Fks[i] = new FkRec { Name = r.ReadInt32(), From = r.ReadInt32(), To = r.ReadInt32(), FromStart = r.ReadInt32(), FromCount = r.ReadInt32(), ToStart = r.ReadInt32(), ToCount = r.ReadInt32() };
                    d.FkCols = ReadInts(r, bytes);
                    var end = r.ReadBytes(4);
                    if (end.Length != 4) return null;
                    for (int i = 0; i < 4; i++) if (end[i] != EndMarker[i]) return null;
                    if (r.BaseStream.Position != bytes.Length) return null;
                    if (d.Stamp.ObjectCount != d.Objects.Length || d.Stamp.ColumnCount != d.Cols.Length) return null;
                    if (!d.IsValid()) return null;
                    return new SchemaSnapshot(d);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void WriteInts(BinaryWriter w, int[] a)
        {
            w.Write(a.Length);
            foreach (int i in a) w.Write(i);
        }

        private static int[] ReadInts(BinaryReader r, byte[] bytes)
        {
            int n = Count(r, bytes, 4);
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = r.ReadInt32();
            return a;
        }

        /// <summary>Reads an element count and rejects counts that cannot fit in the remaining bytes.</summary>
        private static int Count(BinaryReader r, byte[] bytes, int minElementBytes)
        {
            int n = r.ReadInt32();
            long remaining = bytes.Length - r.BaseStream.Position;
            if (n < 0 || (long)n * minElementBytes > remaining) throw new InvalidDataException("bad count");
            return n;
        }
    }
}
