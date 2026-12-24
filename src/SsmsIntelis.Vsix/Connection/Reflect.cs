using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Connection
{
    /// <summary>
    /// Reflection over SSMS types that are not compile-time references (§5.1): cached compiled getters, events bound
    /// with compiled handlers. A missing member is logged once and reads as null (P-21). Never logs values.
    /// </summary>
    internal static class Reflect
    {
        private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly ConcurrentDictionary<string, Func<object, object>> Getters = new ConcurrentDictionary<string, Func<object, object>>(StringComparer.Ordinal);

        /// <summary>Instance property (also explicit interface implementations); null when missing or target is null.</summary>
        public static object Get(object target, string property)
        {
            if (target == null) return null;
            Type t = target.GetType();
            var getter = Getters.GetOrAdd(t.AssemblyQualifiedName + "|" + property, _ => Compile(t, property));
            return getter(target);
        }

        private static Func<object, object> Compile(Type t, string property)
        {
            try
            {
                PropertyInfo pi = Find(t, property);
                if (pi == null || !pi.CanRead || pi.GetIndexParameters().Length != 0)
                {
                    Log.Info("ui-connection-member-missing\t" + t.FullName + "." + property);
                    return _ => null;
                }

                var p = Expression.Parameter(typeof(object), "o");
                var body = Expression.Convert(Expression.Property(Expression.Convert(p, pi.DeclaringType), pi), typeof(object));
                return Expression.Lambda<Func<object, object>>(body, p).Compile();
            }
            catch (Exception ex)
            {
                Log.Error("Reflect.Compile " + t.FullName + "." + property, ex);
                return _ => null;
            }
        }

        private static PropertyInfo Find(Type type, string name)
        {
            for (Type t = type; t != null; t = t.BaseType)
            {
                PropertyInfo p = null;
                try { p = t.GetProperty(name, All | BindingFlags.DeclaredOnly); } catch (AmbiguousMatchException) { }
                if (p != null) return p;
            }

            return type.GetInterfaces().Select(i => i.GetProperty(name, All)).FirstOrDefault(p => p != null);
        }

        /// <summary>A type from an already loaded assembly (never loads one).</summary>
        public static Type FindLoadedType(string assemblySimpleName, string typeFullName)
        {
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (!string.Equals(a.GetName().Name, assemblySimpleName, StringComparison.OrdinalIgnoreCase)) continue;
                    Type t = a.GetType(typeFullName, false, false);
                    if (t != null) return t;
                }
                catch (Exception)
                {
                    // dynamic or broken assemblies: skip
                }
            }

            return null;
        }

        /// <summary>
        /// Subscribes <paramref name="callback"/>(sender, args) to an event known only at runtime. Returns a short
        /// binding description for the log ("ok", "missing", "failed"). The callback runs on the raising thread.
        /// </summary>
        public static string TrySubscribe(Type declaringType, object target, string eventName, Action<object, object> callback, out Action unsubscribe)
        {
            unsubscribe = null;
            try
            {
                if (declaringType == null) return eventName + "=type-missing";
                EventInfo ei = declaringType.GetEvent(eventName, All | BindingFlags.Static);
                if (ei == null)
                {
                    foreach (Type i in declaringType.GetInterfaces())
                        if ((ei = i.GetEvent(eventName)) != null) break;
                }

                if (ei == null) return eventName + "=missing";
                Delegate handler = MakeHandler(ei.EventHandlerType, callback);
                MethodInfo add = ei.GetAddMethod(true), remove = ei.GetRemoveMethod(true);
                object instance = add.IsStatic ? null : target;
                add.Invoke(instance, new object[] { handler });
                unsubscribe = () => remove?.Invoke(instance, new object[] { handler });
                return eventName + "=ok";
            }
            catch (Exception ex)
            {
                Exception inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                return eventName + "=failed:" + inner.GetType().Name;
            }
        }

        private static Delegate MakeHandler(Type delegateType, Action<object, object> callback)
        {
            MethodInfo invoke = delegateType.GetMethod("Invoke");
            ParameterExpression[] ps = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
            Expression sender = ps.Length > 0 ? (Expression)Expression.Convert(ps[0], typeof(object)) : Expression.Constant(null);
            Expression args = ps.Length > 1 ? (Expression)Expression.Convert(ps[1], typeof(object)) : Expression.Constant(null);
            Expression call = Expression.Invoke(Expression.Constant(callback), sender, args);
            if (invoke.ReturnType != typeof(void)) call = Expression.Block(call, Expression.Default(invoke.ReturnType));
            return Expression.Lambda(delegateType, call, ps).Compile();
        }
    }
}
