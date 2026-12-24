using System;
using System.Collections.Generic;
using System.IO;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>Parser for the BuiltinCatalog.txt format (docs/design/builtin-catalog.md section 1).</summary>
    internal static class BuiltinCatalogParser
    {
        private enum Section
        {
            None,
            Unknown,
            Functions,
            Types,
            SysVars,
            SysObjects,
            SysColumns,
            SysParams,
        }

        internal static BuiltinCatalog Parse(TextReader reader)
        {
            try
            {
                return ParseCore(reader);
            }
            catch (Exception ex)
            {
                BuiltinCatalog.LastLoadError = ex;
                return BuiltinCatalog.CreateEmpty();
            }
        }

        private static BuiltinCatalog ParseCore(TextReader reader)
        {
            var interned = new Dictionary<string, string>(StringComparer.Ordinal);
            var functions = new List<BuiltinFunction>();
            var types = new List<BuiltinType>();
            var sysVars = new List<string>();
            var objects = new List<CatalogObject>();
            var columns = new List<List<CatalogColumn>>();
            var parameters = new List<List<CatalogParameter>>();
            var objectIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            Section section = Section.None;
            bool formatSeen = false;

            // Cache of the last resolved object so consecutive column rows do not allocate a key.
            string? lastSchema = null;
            string? lastObject = null;
            int lastId = 0;

            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                ReadOnlySpan<char> span = line.AsSpan();
                if (span.Length == 0 || span[0] == '#')
                {
                    continue;
                }

                if (!formatSeen)
                {
                    // The first significant line must be "@format<TAB>1".
                    ReadOnlySpan<char> rest = span;
                    ReadOnlySpan<char> key = Next(ref rest);
                    ReadOnlySpan<char> value = Next(ref rest);
                    if (!key.Equals("@format".AsSpan(), StringComparison.Ordinal) || !value.Equals("1".AsSpan(), StringComparison.Ordinal))
                    {
                        BuiltinCatalog.LastLoadError = new InvalidDataException("Unsupported BuiltinCatalog format: '" + line + "'.");
                        return BuiltinCatalog.CreateEmpty();
                    }

                    formatSeen = true;
                    continue;
                }

                if (span[0] == '@' && section == Section.None)
                {
                    continue; // @servers and future headers
                }

                if (span[0] == '[')
                {
                    section = ParseSection(span);
                    lastSchema = null;
                    lastObject = null;
                    continue;
                }

                if (section == Section.None || section == Section.Unknown)
                {
                    continue;
                }

                ReadOnlySpan<char> r = span;
                switch (section)
                {
                    case Section.Functions:
                        {
                            ReadOnlySpan<char> name = Next(ref r);
                            ReadOnlySpan<char> cat = Next(ref r);
                            ReadOnlySpan<char> since = Next(ref r);
                            ReadOnlySpan<char> flags = Next(ref r);
                            if (name.Length == 0 || cat.Length != 1)
                            {
                                break;
                            }

                            FunctionCategory category;
                            switch (cat[0])
                            {
                                case 'S': category = FunctionCategory.Scalar; break;
                                case 'A': category = FunctionCategory.Aggregate; break;
                                case 'W': category = FunctionCategory.Window; break;
                                case 'R': category = FunctionCategory.Rowset; break;
                                default: category = FunctionCategory.Scalar; cat = default; break;
                            }

                            if (cat.Length == 0)
                            {
                                break;
                            }

                            functions.Add(new BuiltinFunction(name.ToString(), category, ParseSince(since), HasFlag(flags, "noparens")));
                            break;
                        }

                    case Section.Types:
                        {
                            ReadOnlySpan<char> name = Next(ref r);
                            ReadOnlySpan<char> since = Next(ref r);
                            ReadOnlySpan<char> flags = Next(ref r);
                            if (name.Length == 0)
                            {
                                break;
                            }

                            BuiltinTypeFlags f = BuiltinTypeFlags.None;
                            if (HasFlag(flags, "len")) { f |= BuiltinTypeFlags.Length; }
                            if (HasFlag(flags, "max")) { f |= BuiltinTypeFlags.Max; }
                            if (HasFlag(flags, "prec")) { f |= BuiltinTypeFlags.Precision; }
                            if (HasFlag(flags, "scale")) { f |= BuiltinTypeFlags.Scale; }
                            types.Add(new BuiltinType(name.ToString(), ParseSince(since), f));
                            break;
                        }

                    case Section.SysVars:
                        {
                            ReadOnlySpan<char> name = Next(ref r);
                            if (name.Length > 0)
                            {
                                sysVars.Add(name.ToString());
                            }

                            break;
                        }

                    case Section.SysObjects:
                        {
                            ReadOnlySpan<char> schema = Next(ref r);
                            ReadOnlySpan<char> name = Next(ref r);
                            ReadOnlySpan<char> type = Next(ref r);
                            if (schema.Length == 0 || name.Length == 0)
                            {
                                break;
                            }

                            string schemaS = Intern(interned, schema);
                            string nameS = name.ToString();
                            string key = schemaS + "\t" + nameS;
                            if (objectIds.ContainsKey(key))
                            {
                                break;
                            }

                            int id = -(objects.Count + 1);
                            objectIds.Add(key, id);
                            objects.Add(new CatalogObject(id, schemaS, nameS, MapKind(type)));
                            columns.Add(null!);
                            parameters.Add(null!);
                            break;
                        }

                    case Section.SysColumns:
                        {
                            ReadOnlySpan<char> schema = Next(ref r);
                            ReadOnlySpan<char> obj = Next(ref r);
                            ReadOnlySpan<char> ordinal = Next(ref r);
                            ReadOnlySpan<char> name = Next(ref r);
                            ReadOnlySpan<char> type = Next(ref r);
                            if (!TryResolve(objectIds, interned, schema, obj, ref lastSchema, ref lastObject, ref lastId)
                                || !TryParseInt(ordinal, out int ord) || name.Length == 0)
                            {
                                break;
                            }

                            int index = -lastId - 1;
                            List<CatalogColumn>? list = columns[index];
                            if (list == null)
                            {
                                list = new List<CatalogColumn>();
                                columns[index] = list;
                            }

                            list.Add(new CatalogColumn(name.ToString(), Intern(interned, type), ord, ColumnFlags.None));
                            break;
                        }

                    case Section.SysParams:
                        {
                            ReadOnlySpan<char> schema = Next(ref r);
                            ReadOnlySpan<char> obj = Next(ref r);
                            ReadOnlySpan<char> ordinal = Next(ref r);
                            ReadOnlySpan<char> name = Next(ref r);
                            ReadOnlySpan<char> type = Next(ref r);
                            ReadOnlySpan<char> output = Next(ref r);
                            if (!TryResolve(objectIds, interned, schema, obj, ref lastSchema, ref lastObject, ref lastId)
                                || !TryParseInt(ordinal, out int ord) || name.Length == 0)
                            {
                                break;
                            }

                            int index = -lastId - 1;
                            List<CatalogParameter>? list = parameters[index];
                            if (list == null)
                            {
                                list = new List<CatalogParameter>();
                                parameters[index] = list;
                            }

                            bool isOut = output.Length == 1 && output[0] == '1';
                            list.Add(new CatalogParameter(name.ToString(), Intern(interned, type), ord, isOut, false));
                            break;
                        }
                }
            }

            if (!formatSeen)
            {
                if (objects.Count == 0 && functions.Count == 0)
                {
                    BuiltinCatalog.LastLoadError = new InvalidDataException("BuiltinCatalog text has no @format header.");
                }

                return BuiltinCatalog.CreateEmpty();
            }

            BuiltinFunction[] fa = functions.ToArray();
            Array.Sort(fa, CompareFunctions);

            var colArr = new CatalogColumn[columns.Count][];
            for (int i = 0; i < colArr.Length; i++)
            {
                colArr[i] = columns[i] == null ? new CatalogColumn[0] : columns[i].ToArray();
            }

            var parArr = new CatalogParameter[parameters.Count][];
            for (int i = 0; i < parArr.Length; i++)
            {
                parArr[i] = parameters[i] == null ? new CatalogParameter[0] : parameters[i].ToArray();
            }

            return new BuiltinCatalog(fa, types.ToArray(), sysVars.ToArray(), objects.ToArray(), colArr, parArr);
        }

        private static int CompareFunctions(BuiltinFunction a, BuiltinFunction b)
        {
            int c = StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name);
            return c != 0 ? c : StringComparer.Ordinal.Compare(a.Name, b.Name);
        }

        private static bool TryResolve(
            Dictionary<string, int> objectIds,
            Dictionary<string, string> interned,
            ReadOnlySpan<char> schema,
            ReadOnlySpan<char> obj,
            ref string? lastSchema,
            ref string? lastObject,
            ref int lastId)
        {
            if (lastSchema != null && lastObject != null
                && schema.Equals(lastSchema.AsSpan(), StringComparison.OrdinalIgnoreCase)
                && obj.Equals(lastObject.AsSpan(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (schema.Length == 0 || obj.Length == 0)
            {
                return false;
            }

            string s = Intern(interned, schema);
            string o = obj.ToString();
            if (!objectIds.TryGetValue(s + "\t" + o, out int id))
            {
                return false;
            }

            lastSchema = s;
            lastObject = o;
            lastId = id;
            return true;
        }

        private static Section ParseSection(ReadOnlySpan<char> line)
        {
            if (line.Equals("[functions]".AsSpan(), StringComparison.Ordinal)) { return Section.Functions; }
            if (line.Equals("[types]".AsSpan(), StringComparison.Ordinal)) { return Section.Types; }
            if (line.Equals("[sysvars]".AsSpan(), StringComparison.Ordinal)) { return Section.SysVars; }
            if (line.Equals("[sysobjects]".AsSpan(), StringComparison.Ordinal)) { return Section.SysObjects; }
            if (line.Equals("[syscolumns]".AsSpan(), StringComparison.Ordinal)) { return Section.SysColumns; }
            if (line.Equals("[sysparams]".AsSpan(), StringComparison.Ordinal)) { return Section.SysParams; }
            return Section.Unknown;
        }

        private static ObjectKinds MapKind(ReadOnlySpan<char> type)
        {
            if (type.Equals("V".AsSpan(), StringComparison.Ordinal)) { return ObjectKinds.View; }
            if (type.Equals("P".AsSpan(), StringComparison.Ordinal)
                || type.Equals("X".AsSpan(), StringComparison.Ordinal)
                || type.Equals("PC".AsSpan(), StringComparison.Ordinal))
            {
                return ObjectKinds.Procedure;
            }

            if (type.Equals("IF".AsSpan(), StringComparison.Ordinal)
                || type.Equals("TF".AsSpan(), StringComparison.Ordinal)
                || type.Equals("FT".AsSpan(), StringComparison.Ordinal))
            {
                return ObjectKinds.TableFunction;
            }

            if (type.Equals("FN".AsSpan(), StringComparison.Ordinal) || type.Equals("FS".AsSpan(), StringComparison.Ordinal))
            {
                return ObjectKinds.ScalarFunction;
            }

            return ObjectKinds.None;
        }

        private static byte ParseSince(ReadOnlySpan<char> since)
        {
            return TryParseInt(since, out int v) && v > 0 && v < 256 ? (byte)v : (byte)0;
        }

        private static bool TryParseInt(ReadOnlySpan<char> s, out int value)
        {
            value = 0;
            if (s.Length == 0 || s.Length > 9)
            {
                return false;
            }

            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c < '0' || c > '9')
                {
                    return false;
                }

                value = (value * 10) + (c - '0');
            }

            return true;
        }

        private static bool HasFlag(ReadOnlySpan<char> flags, string flag)
        {
            ReadOnlySpan<char> rest = flags;
            while (rest.Length > 0)
            {
                int comma = rest.IndexOf(',');
                ReadOnlySpan<char> item = comma < 0 ? rest : rest.Slice(0, comma);
                if (item.Equals(flag.AsSpan(), StringComparison.Ordinal))
                {
                    return true;
                }

                if (comma < 0)
                {
                    break;
                }

                rest = rest.Slice(comma + 1);
            }

            return false;
        }

        private static ReadOnlySpan<char> Next(ref ReadOnlySpan<char> rest)
        {
            int tab = rest.IndexOf('\t');
            ReadOnlySpan<char> field;
            if (tab < 0)
            {
                field = rest;
                rest = ReadOnlySpan<char>.Empty;
            }
            else
            {
                field = rest.Slice(0, tab);
                rest = rest.Slice(tab + 1);
            }

            return field;
        }

        private static string Intern(Dictionary<string, string> pool, ReadOnlySpan<char> value)
        {
            string s = value.ToString();
            if (pool.TryGetValue(s, out string? existing))
            {
                return existing;
            }

            pool.Add(s, s);
            return s;
        }
    }
}
