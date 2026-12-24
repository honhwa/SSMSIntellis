using System;
using System.Collections.Concurrent;
using System.Reflection;
using Microsoft.VisualStudio.Text.Editor;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>
    /// Best-effort Copilot / inline-suggestion ("ghost text") probe used only when a placeholder session wants Tab (SSMS-004).
    /// There is no public, stable API in VS 17.x for "an inline suggestion is showing", so this scans the view's property bag for
    /// suggestion/proposal managers and reads a well-known state member by reflection (cached per type). Unknown shapes answer
    /// false. UI thread, called on Tab only (never per keystroke), never throws. Spike (e) in docs/spikes.md is still open:
    /// verify on 22.3.x and the latest 22.x with Copilot enabled (PH4-M2 checklist).
    /// </summary>
    internal static class GhostText
    {
        private static readonly string[] TypeHints = { "Suggestion", "Proposal", "InlineCompletion", "GhostText", "Copilot" };
        private static readonly string[] BoolMembers =
        {
            "HasActiveSuggestion", "IsSuggestionActive", "IsShowingSuggestion", "HasSuggestion", "IsSuggestionDisplayed",
            "IsShowingProposal", "HasProposal", "IsActive", "IsShown", "IsVisible", "IsDisplayed",
        };
        private static readonly string[] ObjectMembers =
        {
            "CurrentSuggestion", "ActiveSuggestion", "CurrentProposal", "ActiveProposal", "SuggestionSession", "ActiveSession", "CurrentSession",
        };

        private static readonly ConcurrentDictionary<Type, Probe> Probes = new ConcurrentDictionary<Type, Probe>();

        /// <summary>True when an inline suggestion appears to be visible; <paramref name="owner"/> is the matching type name (diagnostics only).</summary>
        public static bool IsVisible(ITextView view, out string owner)
        {
            owner = null;
            try
            {
                if (view == null) return false;
                foreach (var kv in view.Properties.PropertyList)
                {
                    object value = kv.Value;
                    if (value == null) continue;
                    Probe probe = Probes.GetOrAdd(value.GetType(), Build);
                    if (probe == null) continue;
                    if (probe.Read(value))
                    {
                        owner = value.GetType().FullName;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("GhostText.IsVisible", ex);
            }

            return false;
        }

        private static Probe Build(Type t)
        {
            try
            {
                string name = t.FullName ?? string.Empty;
                if (name.StartsWith("SsmsIntelis.", StringComparison.Ordinal)) return null;
                bool hinted = false;
                foreach (string h in TypeHints)
                    if (name.IndexOf(h, StringComparison.OrdinalIgnoreCase) >= 0) { hinted = true; break; }
                if (!hinted) return null;

                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                foreach (string m in BoolMembers)
                {
                    PropertyInfo p = t.GetProperty(m, F);
                    if (p != null && p.PropertyType == typeof(bool) && p.GetIndexParameters().Length == 0 && p.GetGetMethod(true) != null)
                        return new Probe(p, isBool: true);
                }

                foreach (string m in ObjectMembers)
                {
                    PropertyInfo p = t.GetProperty(m, F);
                    if (p != null && !p.PropertyType.IsValueType && p.GetIndexParameters().Length == 0 && p.GetGetMethod(true) != null)
                        return new Probe(p, isBool: false);
                }
            }
            catch (Exception ex)
            {
                Log.Error("GhostText.Build", ex);
            }

            return null;
        }

        private sealed class Probe
        {
            private readonly PropertyInfo _p;
            private readonly bool _isBool;

            public Probe(PropertyInfo p, bool isBool)
            {
                _p = p;
                _isBool = isBool;
            }

            public bool Read(object target)
            {
                try
                {
                    object v = _p.GetValue(target, null);
                    return _isBool ? v is bool b && b : v != null;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }
    }
}
