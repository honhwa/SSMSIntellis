#Requires -Version 5.0
<#
.SYNOPSIS
    SPIKE-003: read-only metadata dump of the SSMS connection surface (no SSMS launch, no install).
.DESCRIPTION
    Loads SSMS assemblies in the reflection-only context (no code runs) and writes:
      identities.txt          assembly identities + file versions
      members-<Type>.txt      every member (public + non-public, instance + static) with declaring type/assembly
      events-scan.txt         events and connection-related members found across the scanned assemblies
    Run in a fresh powershell.exe (the reflection-only context cannot be unloaded).
.EXAMPLE
    powershell -NoProfile -File Dump-ConnectionMetadata.ps1 -SsmsRoot 'C:\Program Files\Microsoft SQL Server Management Studio 22\Release' -OutDir C:\Claude\SSMS_Intelis\artifacts\spikes\SPIKE-003\local-22.9\metadata
#>
param(
    [Parameter(Mandatory = $true)][string]$SsmsRoot,
    [Parameter(Mandatory = $true)][string]$OutDir
)
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force $OutDir | Out-Null

$src = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

public static class ConnMetaDump
{
    static string[] _dirs;

    public static void Run(string ide, string outDir)
    {
        _dirs = new[] {
            ide,
            Path.Combine(ide, @"Extensions\Application"),
            Path.Combine(ide, "PublicAssemblies"),
            Path.Combine(ide, "PrivateAssemblies"),
            Path.Combine(ide, @"CommonExtensions\Platform\Shell"),
            Path.Combine(ide, @"CommonExtensions\Microsoft\Editor")
        };
        AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += Resolve;

        string[] files = {
            Path.Combine(ide, "SqlWorkbench.Interfaces.dll"),
            Path.Combine(ide, "Microsoft.SqlServer.RegSvrEnum.dll"),
            Path.Combine(ide, "Microsoft.SqlServer.ConnectionInfo.dll"),
            Path.Combine(ide, @"Extensions\Application\SQLEditors.dll"),
            Path.Combine(ide, "SqlPackageBase.dll")
        };
        var asms = new List<Assembly>();
        var id = new StringBuilder();
        foreach (var f in files)
        {
            var a = Assembly.ReflectionOnlyLoadFrom(f);
            asms.Add(a);
            id.AppendLine(a.FullName + "\t" + f + "\tFileVersion=" + System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileVersion);
        }
        File.WriteAllText(Path.Combine(outDir, "identities.txt"), id.ToString(), new UTF8Encoding(false));

        // Types of interest. Discovered chain first (ServiceCache.ScriptFactory -> CurrentlyActiveWndConnectionInfo -> UIConnectionInfo).
        var wanted = new List<Type>();
        Type serviceCache = FindType(asms, "ServiceCache");
        Add(wanted, serviceCache);
        if (serviceCache != null)
        {
            var sf = serviceCache.GetProperty("ScriptFactory", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (sf != null)
            {
                Add(wanted, sf.PropertyType);
                var cawci = FindProp(sf.PropertyType, "CurrentlyActiveWndConnectionInfo");
                if (cawci != null)
                {
                    Add(wanted, cawci.PropertyType);
                    var uici = FindProp(cawci.PropertyType, "UIConnectionInfo");
                    if (uici != null) Add(wanted, uici.PropertyType);
                }
            }
        }
        foreach (var n in new[] { "UIConnectionInfo", "AdvancedOptions", "IScriptFactory", "ScriptFactory", "CurrentWndConnectionInfo",
                                  "ISqlScriptEditorControl", "IQueryEditorTabDataServices",
                                  "CurrentlyActiveWndConnectionInfo", "ISqlEditorService", "SqlEditorService", "SqlEditorConnectionEventArgs",
                                  "SqlEditorCaptionChangedEventArgs", "ISqlScriptWindowWithConnection", "ConnectionChangeEventArgs",
                                  "NewConnectionForScriptEventHandler", "SVsSqlEditorService", "SSqlEditorService", "ActiveEditorDetails",
                                  "GenericUtilityView", "ISqlToolsWindowWithConnectionState", "NewConnectionForScriptEventArgs" })
            foreach (var t in FindTypes(asms, n)) Add(wanted, t);

        foreach (var t in wanted)
            File.WriteAllText(Path.Combine(outDir, "members-" + Sanitize(t.FullName) + ".txt"), DumpType(t), new UTF8Encoding(false));

        // IL callee lists for the read path and the event implementation (tokens only, no decompilation).
        var il = new StringBuilder();
        foreach (var t in wanted)
        {
            string n = t.Name;
            bool all = n == "SqlEditorService" || n == "ServiceCache" || n == "CurrentlyActiveWndConnectionInfo";
            const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            IEnumerable<MethodBase> ms = t.GetMethods(bf).Cast<MethodBase>().Concat(t.GetConstructors(bf));
            foreach (var m in ms)
            {
                if (!all && m.Name.IndexOf("CurrentlyActiveWnd", StringComparison.Ordinal) < 0) continue;
                il.AppendLine("== " + t.FullName + "::" + Describe(m));
                foreach (var line in Callees(m)) il.AppendLine("   " + line);
            }
        }
        File.WriteAllText(Path.Combine(outDir, "il-callees.txt"), il.ToString(), new UTF8Encoding(false));

        // Who references ISqlEditorService / SqlEditorService / NewConnectionForScript / ConnectionChanged raise sites.
        var refs = new StringBuilder();
        string[] needles = { "SqlEditorService", "ISqlEditorService", "SqlEditorConnectionEventArgs", "NewConnectionForScript", "ConnectionChanged", "ConnectionDisconnected" };
        foreach (var a in asms)
            foreach (var t in SafeTypes(a))
            {
                MethodBase[] ms;
                try { ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Cast<MethodBase>()
                          .Concat(t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)).ToArray(); }
                catch { continue; }
                foreach (var m in ms)
                {
                    var hits = Callees(m).Where(c => needles.Any(x => c.IndexOf(x, StringComparison.Ordinal) >= 0)).Distinct().ToList();
                    if (hits.Count > 0) refs.AppendLine(a.GetName().Name + "\t" + t.FullName + "::" + m.Name + "\t" + string.Join(" | ", hits));
                }
            }
        File.WriteAllText(Path.Combine(outDir, "il-references.txt"), refs.ToString(), new UTF8Encoding(false));

        // Raise sites inside the editor control: who calls the per-editor raise helpers.
        var refs2 = new StringBuilder();
        string[] needles2 = { "::UpdateUIForNewCurrentDatabase", "::OnConnectionDisconnected", "ScriptAndResultsEditorControl::Disconnect",
                              "::BaseHandleOnScriptGotNewConnection", "::ChangeSqlConnection", "::ChangeDatabase", "ConnectionChangeEventArgs::.ctor",
                              "GenericUtilityView::set_ActiveEditorHandle", "::OnActiveEditorHandleChanged", "::SetConnectionInfoToUse" };
        foreach (var a in asms)
            foreach (var t in SafeTypes(a))
            {
                MethodBase[] ms;
                try { ms = t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Cast<MethodBase>()
                          .Concat(t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)).ToArray(); }
                catch { continue; }
                foreach (var m in ms)
                {
                    var hits = Callees(m).Where(c => needles2.Any(x => c.IndexOf(x, StringComparison.Ordinal) >= 0)).Distinct().ToList();
                    if (hits.Count > 0) refs2.AppendLine(a.GetName().Name + "\t" + t.FullName + "::" + m.Name + "\t" + string.Join(" | ", hits));
                }
            }
        File.WriteAllText(Path.Combine(outDir, "il-references-editor.txt"), refs2.ToString(), new UTF8Encoding(false));

        // Scan: events + connection-ish members on every loadable type.
        var scan = new StringBuilder();
        foreach (var a in asms)
        {
            foreach (var t in SafeTypes(a))
            {
                try
                {
                    const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
                    foreach (var e in t.GetEvents(bf))
                        scan.AppendLine("EVENT\t" + a.GetName().Name + "\t" + t.FullName + "\t" + e.Name + "\t" + SafeTypeName(() => e.EventHandlerType));
                    foreach (var m in t.GetMembers(bf))
                    {
                        if (m.MemberType == MemberTypes.Event || m.MemberType == MemberTypes.NestedType) continue;
                        string n = m.Name;
                        if (n.IndexOf("Connect", StringComparison.Ordinal) >= 0 || n.IndexOf("Database", StringComparison.Ordinal) >= 0 ||
                            n.IndexOf("ActiveWnd", StringComparison.Ordinal) >= 0 || n.IndexOf("Disconnect", StringComparison.Ordinal) >= 0)
                            scan.AppendLine("MEMBER\t" + a.GetName().Name + "\t" + t.FullName + "\t" + m.MemberType + "\t" + Describe(m));
                    }
                }
                catch (Exception ex) { scan.AppendLine("ERR\t" + t.FullName + "\t" + ex.GetType().Name + ": " + ex.Message); }
            }
        }
        File.WriteAllText(Path.Combine(outDir, "events-scan.txt"), scan.ToString(), new UTF8Encoding(false));
    }

    static void Add(List<Type> l, Type t) { if (t != null && !l.Contains(t)) l.Add(t); }

    static Dictionary<short, System.Reflection.Emit.OpCode> _ops;

    static List<string> Callees(MethodBase m)
    {
        var result = new List<string>();
        byte[] body;
        try { var mb = m.GetMethodBody(); if (mb == null) return result; body = mb.GetILAsByteArray(); }
        catch { return result; }
        if (_ops == null)
        {
            _ops = new Dictionary<short, System.Reflection.Emit.OpCode>();
            foreach (var f in typeof(System.Reflection.Emit.OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var op = (System.Reflection.Emit.OpCode)f.GetValue(null);
                _ops[op.Value] = op;
            }
        }
        Type[] targs = null, margs = null;
        try { if (m.DeclaringType.IsGenericType) targs = m.DeclaringType.GetGenericArguments(); if (m.IsGenericMethod) margs = m.GetGenericArguments(); } catch { }
        int i = 0;
        while (i < body.Length)
        {
            short code = body[i++];
            if (code == 0xFE && i < body.Length) code = (short)(0xFE00 | body[i++]);
            System.Reflection.Emit.OpCode op;
            if (!_ops.TryGetValue(code, out op)) break;
            int size;
            switch (op.OperandType)
            {
                case System.Reflection.Emit.OperandType.InlineNone: size = 0; break;
                case System.Reflection.Emit.OperandType.ShortInlineBrTarget:
                case System.Reflection.Emit.OperandType.ShortInlineI:
                case System.Reflection.Emit.OperandType.ShortInlineVar: size = 1; break;
                case System.Reflection.Emit.OperandType.InlineVar: size = 2; break;
                case System.Reflection.Emit.OperandType.InlineI8:
                case System.Reflection.Emit.OperandType.InlineR: size = 8; break;
                case System.Reflection.Emit.OperandType.InlineSwitch:
                    int n = BitConverter.ToInt32(body, i); size = 4 + 4 * n; break;
                default: size = 4; break;
            }
            if (op.OperandType == System.Reflection.Emit.OperandType.InlineMethod || op.OperandType == System.Reflection.Emit.OperandType.InlineField ||
                op.OperandType == System.Reflection.Emit.OperandType.InlineTok || op.OperandType == System.Reflection.Emit.OperandType.InlineType)
            {
                int tok = BitConverter.ToInt32(body, i);
                string s;
                try
                {
                    var mem = m.Module.ResolveMember(tok, targs, margs);
                    s = op.Name + " " + (mem.DeclaringType != null ? mem.DeclaringType.FullName + "::" : "") + mem.Name;
                }
                catch (Exception ex) { s = op.Name + " <token 0x" + tok.ToString("X8") + " " + ex.GetType().Name + ">"; }
                result.Add(s);
            }
            i += size;
        }
        return result;
    }

    static PropertyInfo FindProp(Type t, string name)
    {
        for (var c = t; c != null; c = SafeBase(c))
        {
            var p = c.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            if (p != null) return p;
        }
        if (t.IsInterface)
            foreach (var i in t.GetInterfaces()) { var p = i.GetProperty(name); if (p != null) return p; }
        return null;
    }

    static Type SafeBase(Type t) { try { return t.BaseType; } catch { return null; } }

    static Type FindType(List<Assembly> asms, string simple)
    {
        return FindTypes(asms, simple).FirstOrDefault();
    }

    static IEnumerable<Type> FindTypes(List<Assembly> asms, string simple)
    {
        foreach (var a in asms)
            foreach (var t in SafeTypes(a))
                if (string.Equals(t.Name, simple, StringComparison.Ordinal)) yield return t;
    }

    static Type[] SafeTypes(Assembly a)
    {
        try { return a.GetTypes(); }
        catch (ReflectionTypeLoadException ex) { return ex.Types.Where(x => x != null).ToArray(); }
    }

    static string Sanitize(string s) { return s.Replace('+', '_').Replace('`', '_'); }

    static string SafeTypeName(Func<Type> f)
    {
        try { var t = f(); return t == null ? "<null>" : t.FullName ?? t.Name; } catch (Exception ex) { return "<unresolved " + ex.GetType().Name + ">"; }
    }

    static string Describe(MemberInfo m)
    {
        try
        {
            var p = m as PropertyInfo;
            if (p != null)
            {
                string acc = (p.GetGetMethod(true) != null ? "get" + Vis(p.GetGetMethod(true)) + ";" : "") +
                             (p.GetSetMethod(true) != null ? "set" + Vis(p.GetSetMethod(true)) + ";" : "");
                var idx = p.GetIndexParameters();
                return p.Name + (idx.Length > 0 ? "[" + string.Join(",", idx.Select(x => SafeTypeName(() => x.ParameterType))) + "]" : "") +
                       " : " + SafeTypeName(() => p.PropertyType) + " {" + acc + "}";
            }
            var f = m as FieldInfo;
            if (f != null) return f.Name + " : " + SafeTypeName(() => f.FieldType) + (f.IsStatic ? " static" : "") + (f.IsPublic ? " public" : " nonpublic");
            var mb = m as MethodBase;
            if (mb != null)
            {
                string ret = mb is MethodInfo ? SafeTypeName(() => ((MethodInfo)mb).ReturnType) : "ctor";
                return mb.Name + "(" + string.Join(", ", mb.GetParameters().Select(x => SafeTypeName(() => x.ParameterType) + " " + x.Name)) + ") : " + ret + Vis(mb) + (mb.IsStatic ? " static" : "");
            }
            var e = m as EventInfo;
            if (e != null) return e.Name + " : " + SafeTypeName(() => e.EventHandlerType);
            return m.Name;
        }
        catch (Exception ex) { return m.Name + " <describe failed " + ex.GetType().Name + ">"; }
    }

    static string Vis(MethodBase mb)
    {
        if (mb == null) return "";
        if (mb.IsPublic) return "(public)";
        if (mb.IsFamily || mb.IsFamilyOrAssembly) return "(protected)";
        if (mb.IsAssembly) return "(internal)";
        return "(private)";
    }

    static string DumpType(Type t)
    {
        var sb = new StringBuilder();
        sb.AppendLine("TYPE\t" + t.AssemblyQualifiedName);
        sb.AppendLine("KIND\t" + (t.IsInterface ? "interface" : t.IsValueType ? "struct" : "class") + (t.IsSealed ? " sealed" : "") + (t.IsAbstract ? " abstract" : "") + (t.IsPublic || t.IsNestedPublic ? " public" : " nonpublic"));
        try { sb.AppendLine("INTERFACES\t" + string.Join(", ", t.GetInterfaces().Select(i => i.FullName))); } catch (Exception ex) { sb.AppendLine("INTERFACES\t<err " + ex.GetType().Name + ">"); }
        try { foreach (var ca in CustomAttributeData.GetCustomAttributes(t)) sb.AppendLine("ATTRIBUTE\t" + ca.ToString()); } catch (Exception ex) { sb.AppendLine("ATTRIBUTE\t<err " + ex.GetType().Name + ">"); }
        sb.AppendLine("columns: memberType\tdeclaringType\tdeclaringAssembly\tsignature");
        var chain = new List<Type>();
        for (var c = t; c != null; c = SafeBase(c)) { chain.Add(c); if (c.FullName == "System.Object") break; }
        if (t.IsInterface) try { chain.AddRange(t.GetInterfaces()); } catch { }
        foreach (var c in chain)
        {
            if (c.FullName == "System.Object") continue;
            const BindingFlags bf = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
            MemberInfo[] members;
            try { members = c.GetMembers(bf); } catch (Exception ex) { sb.AppendLine("ERR\t" + c.FullName + "\t" + ex.Message); continue; }
            foreach (var m in members.OrderBy(x => x.MemberType.ToString(), StringComparer.Ordinal).ThenBy(x => x.Name, StringComparer.Ordinal))
            {
                if (m.MemberType == MemberTypes.Method && ((MethodInfo)m).IsSpecialName) continue; // accessors shown on properties/events
                sb.AppendLine(m.MemberType + "\t" + c.FullName + "\t" + c.Assembly.GetName().FullName + "\t" + Describe(m));
            }
        }
        return sb.ToString();
    }

    static Assembly Resolve(object sender, ResolveEventArgs args)
    {
        var name = new AssemblyName(args.Name);
        foreach (var loaded in AppDomain.CurrentDomain.ReflectionOnlyGetAssemblies())
            if (string.Equals(loaded.GetName().Name, name.Name, StringComparison.OrdinalIgnoreCase)) return loaded;
        foreach (var d in _dirs)
        {
            var p = Path.Combine(d, name.Name + ".dll");
            if (File.Exists(p)) return Assembly.ReflectionOnlyLoadFrom(p);
        }
        try { return Assembly.ReflectionOnlyLoad(args.Name); } catch { }
        // Last resort: search the whole install once per miss.
        string root = Path.GetFullPath(Path.Combine(_dirs[0], @"..\.."));
        var hit = Directory.EnumerateFiles(root, name.Name + ".dll", SearchOption.AllDirectories).FirstOrDefault();
        return hit != null ? Assembly.ReflectionOnlyLoadFrom(hit) : null;
    }
}
'@

Add-Type -TypeDefinition $src -Language CSharp -ReferencedAssemblies System.Core
[ConnMetaDump]::Run((Join-Path $SsmsRoot 'Common7\IDE'), $OutDir)
Get-ChildItem $OutDir | Select-Object Name, Length
