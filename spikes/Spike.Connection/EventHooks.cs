using System;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace Spike.Connection
{
    /// <summary>
    /// Subscribes to SSMS events whose delegate/args types are only known at runtime (SqlEditors, SqlPackageBase,
    /// or SqlWorkbench.Interfaces types that may not exist on 22.3). Handlers are compiled lambdas that forward
    /// (source, args[]) to one callback. The callback runs on the raising thread and must not throw.
    /// </summary>
    internal static class EventHooks
    {
        public static Delegate MakeHandler(Type delegateType, string source, Action<string, object[]> callback)
        {
            var invoke = delegateType.GetMethod("Invoke");
            var ps = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType, p.Name)).ToArray();
            var arr = Expression.NewArrayInit(typeof(object), ps.Select(p => (Expression)Expression.Convert(p, typeof(object))));
            Expression call = Expression.Invoke(Expression.Constant(callback), Expression.Constant(source), arr);
            if (invoke.ReturnType != typeof(void)) call = Expression.Block(call, Expression.Default(invoke.ReturnType));
            return Expression.Lambda(delegateType, call, ps).Compile();
        }

        /// <summary>Adds a handler for event <paramref name="eventName"/> declared on <paramref name="declaringType"/> (instance or static).</summary>
        public static string TrySubscribe(Type declaringType, object target, string eventName, string source, Action<string, object[]> callback)
        {
            try
            {
                if (declaringType == null) return source + "=<type missing>";
                var ei = declaringType.GetEvent(eventName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                if (ei == null) return source + "=<event missing>";
                var handler = MakeHandler(ei.EventHandlerType, source, callback);
                var add = ei.GetAddMethod(true);
                add.Invoke(add.IsStatic ? null : target, new object[] { handler });
                return source + "=ok(" + ei.EventHandlerType.Name + ")";
            }
            catch (Exception ex)
            {
                var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                return source + "=<failed " + inner.GetType().Name + ": " + inner.Message + ">";
            }
        }
    }
}
