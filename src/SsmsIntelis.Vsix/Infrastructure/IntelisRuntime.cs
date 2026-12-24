using System;
using System.Threading;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Host.Snippets;
using SsmsIntelis.Host.Usage;
using SsmsIntelis.Metadata.Cache;
using SsmsIntelis.Metadata.Service;

namespace SsmsIntelis.Vsix.Infrastructure
{
    /// <summary>
    /// Process-wide state shared by the package and the MEF parts. <see cref="Enabled"/> stays false until the
    /// package guards pass, so MEF parts created earlier pass everything through (P-22).
    /// </summary>
    internal static class IntelisRuntime
    {
        private static volatile bool _enabled;
        private static volatile IntelisOptions _options = IntelisOptions.Default;
        private static ConnectionTracker _tracker;

        public static bool Enabled => _enabled && _options.Enabled;

        public static IntelisOptions Options => _options;

        public static ConnectionTracker Tracker => Volatile.Read(ref _tracker);

        public static IAsyncCompletionBroker Broker { get; set; }

        private static SnippetLibrary _snippets;

        /// <summary>Shared snippet library (owned and disposed by the package); null until the package created it.</summary>
        public static SnippetLibrary Snippets => Volatile.Read(ref _snippets);

        /// <summary>
        /// Any thread, cheap: creates the library once (default + team + user layers, read-only, never creates folders), hands it to
        /// every open view and applies the folder options. Disk reads run on the thread pool inside SnippetLibrary.
        /// </summary>
        public static void InitSnippets()
        {
            if (Volatile.Read(ref _snippets) != null) return;
            var lib = new SnippetLibrary(new PhysicalSnippetFileSystem(), new FolderWatcher(), m => Log.Info(m));
            if (Interlocked.CompareExchange(ref _snippets, lib, null) != null) { lib.Dispose(); return; }
            foreach (var s in Sessions.Keys) s.Controller.Snippets = lib;
            lib.Configure(_options);
        }

        /// <summary>Package dispose: stops watchers; views keep the last catalog until they close.</summary>
        public static void DisposeSnippets()
        {
            try { Volatile.Read(ref _snippets)?.Dispose(); }
            catch (Exception ex) { Log.Error("IntelisRuntime.DisposeSnippets", ex); }
        }

        private static UsageStore _usage;

        /// <summary>Shared "most picked first" store (owned and disposed by the package); null until the package created it.</summary>
        public static UsageStore Usage => Volatile.Read(ref _usage);

        /// <summary>Any thread, cheap (the constructor does no disk I/O): creates the store once and hands it to every open view.</summary>
        public static void InitUsage()
        {
            if (Volatile.Read(ref _usage) != null) return;
            var store = new UsageStore(log: m => Log.Info(m));
            if (Interlocked.CompareExchange(ref _usage, store, null) != null) { store.Dispose(); return; }
            foreach (var s in Sessions.Keys) s.Controller.Usage = store;
        }

        /// <summary>Package dispose: writes pending picks to disk (UsageStore.Dispose flushes).</summary>
        public static void DisposeUsage()
        {
            try { Volatile.Read(ref _usage)?.Dispose(); }
            catch (Exception ex) { Log.Error("IntelisRuntime.DisposeUsage", ex); }
        }

        /// <summary>Live tracked SQL views (ViewListener adds/removes).</summary>
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<Editor.ViewSession, byte> Sessions =
            new System.Collections.Concurrent.ConcurrentDictionary<Editor.ViewSession, byte>();

        /// <summary>Raised after <see cref="SetOptions"/> (any thread).</summary>
        public static event Action OptionsChanged;

        /// <summary>Replaces the options live (options page, Enable suggestions command); every open view's controller follows (P-22).</summary>
        public static void SetOptions(IntelisOptions options)
        {
            _options = (options ?? IntelisOptions.Default).Validate();
            foreach (var s in Sessions.Keys) s.Controller.Options = _options;
            try { Snippets?.Configure(_options); } catch (Exception ex) { Log.Error("IntelisRuntime.Snippets.Configure", ex); }
            try { OptionsChanged?.Invoke(); } catch (Exception ex) { Log.Error("IntelisRuntime.OptionsChanged", ex); }
        }

        public static void Enable() => _enabled = true;

        public static void Disable() => _enabled = false;

        // Session lifetime counters for SPIKE-006 note (c); no per-key strings.
        public static int SessionsWithItems;
        public static int SessionsShortLived;   // dismissed < 1 s after items, not committed
        public static int SessionsCommitted;

        // SSMS-002 F1 diagnostics (counts and type names only, never text).
        public static int TypecharSelfStarts;   // typed char could start, editor left no session, we triggered one
        public static int ForeignInvokes;       // Invoke triggers not raised by our Ctrl+Space (legacy LS via the shim)
        public static int FirstSessionRestarts; // H1: editor-dismissed first sessions restarted (once per view)
        public static int DigitDismissals;      // F3: open session closed because a number is being typed

        /// <summary>D-027: probe chords no Global/Text Editor binding uses (set once by the chord check; " | " separated).</summary>
        public static string FreeChords;

        /// <summary>Who dismissed short-lived uncommitted sessions: first caller type outside the async completion internals.</summary>
        public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, int> ShortLivedDismissers =
            new System.Collections.Concurrent.ConcurrentDictionary<string, int>(StringComparer.Ordinal);

        /// <summary>Background thread only (DiskCache touches the disk).</summary>
        public static void InitTracker()
        {
            if (Volatile.Read(ref _tracker) != null) return;
            var filter = _options.ToConnectionFilter();
            var svc = new MetadataService(new DiskCache(DiskCache.DefaultRoot), filter: filter, log: Log.Info);
            // Referenced databases (D-028) obey the same filter as the service; the cap is Host's default.
            var t = new ConnectionTracker(new MetadataGateway(svc),
                maxReferencedDatabases: _options.MaxReferencedDatabases,
                isAllowed: filter.IsAllowed,
                log: Log.Info);
            if (Interlocked.CompareExchange(ref _tracker, t, null) != null) t.Dispose();
        }
    }
}
