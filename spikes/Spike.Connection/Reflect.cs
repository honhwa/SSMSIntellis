using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;

namespace Spike.Connection
{
    /// <summary>
    /// Reflection with cached compiled delegates (§5.1/§5.7). Lookups are keyed by the runtime Type, so a RegSvrEnum
    /// 17.100 and 18.100 UIConnectionInfo each get their own delegates. A missing member is logged once and returns null.
    /// Thread-safe; building a delegate does no I/O.
    /// </summary>
    internal static class Reflect
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        private static readonly ConcurrentDictionary<(Type, string), Func<object, object>> Getters =
            new ConcurrentDictionary<(Type, string), Func<object, object>>();

        private static readonly ConcurrentDictionary<(Type, string), Func<object, object, object>> Calls1 =
            new ConcurrentDictionary<(Type, string), Func<object, object, object>>();

        /// <summary>Reads property <paramref name="name"/> of <paramref name="target"/>. Null target or missing member -> null.</summary>
        public static object Get(object target, string name)
        {
            if (target == null) return null;
            var g = Getter(target.GetType(), name);
            return g?.Invoke(target);
        }

        public static Func<object, object> Getter(Type type, string name)
        {
            return Getters.GetOrAdd((type, name), key => BuildGetter(key.Item1, key.Item2));
        }

        /// <summary>Static property getter, e.g. ServiceCache.ScriptFactory.</summary>
        public static Func<object> StaticGetter(Type type, string name)
        {
            var g = Getter(type, name);
            if (g == null) return null;
            return () => g(null);
        }

        /// <summary>Instance method with one argument, e.g. ISqlEditorService.GetUIConnectionInfoForSpecificQueryEditor(string).</summary>
        public static Func<object, object, object> Method1(Type type, string name)
        {
            return Calls1.GetOrAdd((type, name), key => BuildMethod1(key.Item1, key.Item2));
        }

        private static readonly ConcurrentDictionary<(Type, string), Func<object, object>> Calls0 =
            new ConcurrentDictionary<(Type, string), Func<object, object>>();

        /// <summary>Instance method without arguments, e.g. ISqlEditorService.GetActiveEditorMoniker().</summary>
        public static Func<object, object> Method0(Type type, string name)
        {
            return Calls0.GetOrAdd((type, name), key =>
            {
                try
                {
                    var m = key.Item1.GetMethod(key.Item2, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, Type.EmptyTypes, null);
                    if (m == null || m.ReturnType == typeof(void))
                    {
                        SpikeLog.Write("member-missing", "type=" + key.Item1.AssemblyQualifiedName + "\tmember=" + key.Item2 + "()");
                        return null;
                    }
                    var obj = Expression.Parameter(typeof(object), "o");
                    var body = Expression.Convert(Expression.Call(Expression.Convert(obj, m.DeclaringType), m), typeof(object));
                    return Expression.Lambda<Func<object, object>>(body, obj).Compile();
                }
                catch (Exception ex)
                {
                    SpikeLog.Write("delegate-failed", "type=" + key.Item1.FullName + "\tmember=" + key.Item2 + "()\terr=" + ex.GetType().Name + ": " + ex.Message);
                    return null;
                }
            });
        }

        public static PropertyInfo FindProperty(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                PropertyInfo p;
                try { p = t.GetProperty(name, All); }
                catch (AmbiguousMatchException) { p = null; }
                if (p != null && p.GetIndexParameters().Length == 0 && p.GetGetMethod(true) != null) return p;
            }
            if (type.IsInterface)
            {
                foreach (var i in type.GetInterfaces())
                {
                    var p = i.GetProperty(name, All);
                    if (p != null && p.GetIndexParameters().Length == 0) return p;
                }
            }
            return null;
        }

        private static Func<object, object> BuildGetter(Type type, string name)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                var p = FindProperty(type, name);
                if (p == null)
                {
                    SpikeLog.Write("member-missing", "type=" + type.AssemblyQualifiedName + "\tmember=" + name);
                    return null;
                }
                var getter = p.GetGetMethod(true);
                var obj = Expression.Parameter(typeof(object), "o");
                Expression instance = getter.IsStatic ? null : Expression.Convert(obj, p.DeclaringType);
                var body = Expression.Convert(Expression.Property(instance, p), typeof(object));
                var fn = Expression.Lambda<Func<object, object>>(body, obj).Compile();
                SpikeLog.Write("delegate-built",
                    "type=" + type.FullName + "\tmember=" + name + "\tpropType=" + p.PropertyType.FullName +
                    "\tdeclaringType=" + p.DeclaringType.FullName + "\tdeclaringAsm=" + p.DeclaringType.Assembly.FullName +
                    "\tpublic=" + (getter.IsPublic ? "1" : "0") + "\tbuildMs=" + sw.Elapsed.TotalMilliseconds.ToString("0.000"));
                return fn;
            }
            catch (Exception ex)
            {
                SpikeLog.Write("delegate-failed", "type=" + type.FullName + "\tmember=" + name + "\terr=" + ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        private static Func<object, object, object> BuildMethod1(Type type, string name)
        {
            try
            {
                MethodInfo m = null;
                for (var t = type; t != null && m == null; t = t.BaseType)
                {
                    foreach (var c in t.GetMethods(All))
                        if (string.Equals(c.Name, name, StringComparison.Ordinal) && c.GetParameters().Length == 1 && !c.IsStatic) { m = c; break; }
                }
                if (m == null && type.IsInterface)
                {
                    foreach (var c in type.GetMethods())
                        if (string.Equals(c.Name, name, StringComparison.Ordinal) && c.GetParameters().Length == 1) { m = c; break; }
                }
                if (m == null)
                {
                    SpikeLog.Write("member-missing", "type=" + type.AssemblyQualifiedName + "\tmember=" + name + "(1)");
                    return null;
                }
                var obj = Expression.Parameter(typeof(object), "o");
                var arg = Expression.Parameter(typeof(object), "a");
                var call = Expression.Call(Expression.Convert(obj, m.DeclaringType), m,
                    Expression.Convert(arg, m.GetParameters()[0].ParameterType));
                Expression body = m.ReturnType == typeof(void)
                    ? (Expression)Expression.Block(call, Expression.Constant(null))
                    : Expression.Convert(call, typeof(object));
                var fn = Expression.Lambda<Func<object, object, object>>(body, obj, arg).Compile();
                SpikeLog.Write("delegate-built", "type=" + type.FullName + "\tmember=" + name + "(1)\treturn=" + m.ReturnType.FullName +
                                                 "\tdeclaringAsm=" + m.DeclaringType.Assembly.FullName);
                return fn;
            }
            catch (Exception ex)
            {
                SpikeLog.Write("delegate-failed", "type=" + type.FullName + "\tmember=" + name + "(1)\terr=" + ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        /// <summary>Finds a type in an already loaded assembly (ordinal simple-name match). Never loads anything.</summary>
        public static Type FindLoadedType(string assemblySimpleName, string typeFullName)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string n;
                try { n = a.GetName().Name; } catch { continue; }
                if (!string.Equals(n, assemblySimpleName, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var t = a.GetType(typeFullName, false, false);
                    if (t != null) return t;
                }
                catch { }
            }
            return null;
        }

        /// <summary>Every loaded assembly whose simple name matches (to detect a double-loaded RegSvrEnum).</summary>
        public static string DescribeLoaded(string assemblySimpleName)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    var an = a.GetName();
                    if (!string.Equals(an.Name, assemblySimpleName, StringComparison.OrdinalIgnoreCase)) continue;
                    if (sb.Length > 0) sb.Append(" || ");
                    sb.Append(a.FullName).Append(" @ ").Append(a.IsDynamic ? "<dynamic>" : a.Location);
                }
                catch { }
            }
            return sb.Length == 0 ? "<not loaded>" : sb.ToString();
        }
    }
}
