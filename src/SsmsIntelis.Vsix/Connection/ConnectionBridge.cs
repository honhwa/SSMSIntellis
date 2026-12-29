using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.SqlServer.Management.UI.VSIntegration.Editors;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Threading;
using SsmsIntelis.Host.Connections;
using SsmsIntelis.Vsix.Editor;
using SsmsIntelis.Vsix.Infrastructure;
using Task = System.Threading.Tasks.Task;

// VSTHRD010: every COM/DTE call below runs on the UI thread (asserted at the entry points or reached via SwitchToMainThreadAsync).
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix.Connection
{
    /// <summary>
    /// SSMS-002 ConnectionBridge (§5.7, SPIKE-003 F1–F4). Produces <see cref="ConnectionFacts"/> per query window and
    /// hands them to Host's <see cref="ConnectionTracker"/>; it decides nothing itself.
    /// Triggers: per-editor ConnectionChanged/ConnectionDisconnected/NewConnectionForScript (primary, 0–2 ms),
    /// ISqlEditorService ConnectionChanged/ConnectionDisconnected (if present; maybe absent on 22.3), focus poll on the
    /// view's own frame (never the active-window read of another window, F3), and Query.Execute → NotifyExecuted.
    /// Handlers do no I/O and only queue work; reads run on the UI thread and cost a few property reads.
    /// </summary>
    internal sealed class ConnectionBridge
    {
        private const string VsIntegrationNs = "Microsoft.SqlServer.Management.UI.VSIntegration.";
        private const string SqlEditorCmdSet = "{52692960-56BC-4989-B5D3-94C47A513E8D}"; // Query.Execute = id 1 (SPIKE-003 log)
        private const int QueryExecuteId = 1;
        private static readonly int[] ExecuteNotifyDelaysMs = { 1000, 4000 };

        private static ConnectionBridge _instance;

        private readonly JoinableTaskFactory _jtf;
        private readonly ConditionalWeakTable<object, ViewSession> _byDocView = new ConditionalWeakTable<object, ViewSession>();
        private EnvDTE.CommandEvents _execEvents; // rooted, or the COM sink is collected
        private ViewSession _active;
        private int _frameViaSite, _frameViaSelection, _frameMissing;

        private ConnectionBridge(JoinableTaskFactory jtf) { _jtf = jtf; }

        public static ConnectionBridge Instance => Volatile.Read(ref _instance);

        /// <summary>The query window that had focus last (UI thread).</summary>
        public ViewSession Active => _active;

        /// <summary>UI thread. Binds the service and execute events, then attaches views created before the package finished loading.</summary>
        public static void Start(JoinableTaskFactory jtf)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (Instance != null) return;
            var b = new ConnectionBridge(jtf);
            string svc = b.BindService();
            string exec = b.BindExecute();
            Log.Info("connection-bridge\t" + svc + "\t" + exec);
            Volatile.Write(ref _instance, b);
            IntelisRuntime.OptionsChanged += b.OnOptionsChanged;
            var tracker = IntelisRuntime.Tracker;
            if (tracker != null) tracker.ReferencedDatabaseReady += b.OnReferencedDatabaseReady;
            foreach (var s in IntelisRuntime.Sessions.Keys) b.Attach(s);
        }

        // ------------------------------------------------------------------ view lifetime (UI thread)

        public void Attach(ViewSession s)
        {
            try
            {
                Resolve(s, allowSelection: false);
                Read(s, FactSource.FocusPoll, disconnect: false);
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.Attach", ex);
            }
        }

        public void OnFocus(ViewSession s)
        {
            try
            {
                _active = s;
                Resolve(s, allowSelection: true);
                Read(s, FactSource.FocusPoll, disconnect: false);
                StatusPresenter.Instance?.UpdateNow();
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnFocus", ex);
            }
        }

        public void Detach(ViewSession s)
        {
            try
            {
                if (ReferenceEquals(_active, s)) _active = null;
                s.UnhookDocView?.Invoke();
                s.UnhookDocView = null;
                if (s.DocView != null) _byDocView.Remove(s.DocView);
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.Detach", ex);
            }
        }

        /// <summary>Re-read every window when suggestions are switched back on (reads are skipped while off).</summary>
        private void OnOptionsChanged()
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = _jtf.RunAsync(async () =>
            {
                try
                {
                    await _jtf.SwitchToMainThreadAsync();
                    if (IntelisRuntime.Enabled)
                        foreach (var s in IntelisRuntime.Sessions.Keys) Read(s, FactSource.FocusPoll, disconnect: false);
                    StatusPresenter.Instance?.UpdateNow();
                }
                catch (Exception ex)
                {
                    Log.Error("ConnectionBridge.OnOptionsChanged", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        // ------------------------------------------------------------------ referenced databases (D-028, SSMS-003)

        /// <summary>
        /// Tracker thread: a referenced database finished loading for <paramref name="frameId"/>. Only the active view is
        /// considered. UI thread: capture snapshot and caret (no session open); background: Host decides
        /// (<c>ShouldRestartAfterLoad</c>); UI thread: open our session if nothing changed meanwhile. No I/O on the UI thread.
        /// </summary>
        private void OnReferencedDatabaseReady(string frameId, string db)
        {
            try
            {
                if (!IntelisRuntime.Enabled || string.IsNullOrEmpty(frameId) || string.IsNullOrEmpty(db)) return;
                ViewSession s = _active;
                if (s == null || !string.Equals(s.FrameId, frameId, StringComparison.Ordinal)) return;
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = _jtf.RunAsync(() => RestartAfterLoadAsync(s, db));
#pragma warning restore VSSDK007
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnReferencedDatabaseReady", ex);
            }
        }

        private async Task RestartAfterLoadAsync(ViewSession s, string db)
        {
            try
            {
                await _jtf.SwitchToMainThreadAsync();
                if (!CanRestart(s)) return;
                ITextSnapshot snapshot = s.View.TextSnapshot;
                int caret = s.View.Caret.Position.BufferPosition.Position;

                await System.Threading.Tasks.TaskScheduler.Default;
                bool restart = s.ShouldRestartAfterLoad(snapshot, caret, db);
                if (!restart) return;

                await _jtf.SwitchToMainThreadAsync();
                if (!CanRestart(s) || s.View.TextSnapshot != snapshot || s.View.Caret.Position.BufferPosition.Position != caret) return;
                Log.Info("cross-db restart db=" + db);
                s.TakeTypechar(); // not a keystroke: the restart list must not count as Compute latency
                s.Filter?.TriggerExplicit();
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.RestartAfterLoad", ex);
            }
        }

        /// <summary>UI thread: enabled, still the active open view, and no completion session open on it.</summary>
        private bool CanRestart(ViewSession s)
        {
            if (!IntelisRuntime.Enabled || s.View.IsClosed || !ReferenceEquals(_active, s) || s.Filter == null) return false;
            var open = IntelisRuntime.Broker?.GetSession(s.View);
            return open == null || open.IsDismissed;
        }

        // ------------------------------------------------------------------ reads

        private static void Read(ViewSession s, FactSource source, bool disconnect)
        {
            var tracker = IntelisRuntime.Tracker;
            if (!IntelisRuntime.Enabled || tracker == null || s == null) return;

            object ui;
            bool? isConnected;
            if (s.DocView != null)
            {
                isConnected = Reflect.Get(s.DocView, "IsConnected") as bool?;
                ui = Reflect.Get(s.DocView, "Connection");
            }
            else if (source == FactSource.FocusPoll && ReferenceEquals(Instance?._active, s))
            {
                // Frame unresolved: the active-window read, only for the focused view (it can return OE's connection, F3).
                isConnected = null;
                ui = ActiveWindowConnection();
            }
            else return;

            tracker.OnFacts(UiConnectionFacts.Build(s.FrameId, ui, isConnected, source, disconnect));
        }

        private static object ActiveWindowConnection()
        {
            var factory = Package.GetGlobalService(typeof(IScriptFactory)) as IScriptFactory;
            CurrentlyActiveWndConnectionInfo info = factory?.CurrentlyActiveWndConnectionInfo;
            if (info == null) return null;
            try { return Reflect.Get(info, "UIConnectionInfo"); }
            catch (ArgumentOutOfRangeException) { return null; } // empty connection group = not connected (SPIKE-003)
        }

        // ------------------------------------------------------------------ frame and per-editor events

        private void Resolve(ViewSession s, bool allowSelection)
        {
            if (s.DocView != null) return;
            IVsWindowFrame frame = FrameFromSite(s.VsView);
            if (frame != null) Interlocked.Increment(ref _frameViaSite);
            else if (allowSelection && (frame = FocusedDocumentFrame()) != null) Interlocked.Increment(ref _frameViaSelection);
            if (frame == null)
            {
                if (allowSelection && Interlocked.Increment(ref _frameMissing) == 1) Log.Info("frame-unresolved\t" + s.FrameId);
                return;
            }

            if (frame.GetProperty((int)__VSFPROPID.VSFPROPID_DocView, out object docView) != VSConstants.S_OK || docView == null) return;
            if (_byDocView.TryGetValue(docView, out ViewSession owner) && !ReferenceEquals(owner, s)) return; // another view of the same window (split)
            s.Frame = frame;
            s.DocView = docView;
            if (owner == null) _byDocView.Add(docView, s);
            Hook(s, docView);
        }

        private static IVsWindowFrame FrameFromSite(IVsTextView view)
        {
            if (!(view is IObjectWithSite ows)) return null;
            Guid iid = typeof(Microsoft.VisualStudio.OLE.Interop.IServiceProvider).GUID;
            ows.GetSite(ref iid, out IntPtr site);
            if (site == IntPtr.Zero) return null;
            try
            {
                var sp = Marshal.GetObjectForIUnknown(site) as Microsoft.VisualStudio.OLE.Interop.IServiceProvider;
                if (sp == null) return null;
                using (var provider = new ServiceProvider(sp))
                    return provider.GetService(typeof(SVsWindowFrame)) as IVsWindowFrame;
            }
            finally
            {
                Marshal.Release(site);
            }
        }

        private static IVsWindowFrame FocusedDocumentFrame()
        {
            var sel = Package.GetGlobalService(typeof(SVsShellMonitorSelection)) as IVsMonitorSelection;
            if (sel == null) return null;
            return sel.GetCurrentElementValue((uint)VSConstants.VSSELELEMID.SEID_DocumentFrame, out object f) == VSConstants.S_OK ? f as IVsWindowFrame : null;
        }

        private void Hook(ViewSession s, object docView)
        {
            Type t = docView.GetType();
            string r = Reflect.TrySubscribe(t, docView, "ConnectionChanged", (o, e) => OnEditorEvent(docView, false), out Action u1) + "," +
                       Reflect.TrySubscribe(t, docView, "ConnectionDisconnected", (o, e) => OnEditorEvent(docView, true), out Action u2) + "," +
                       Reflect.TrySubscribe(t, docView, "NewConnectionForScript", (o, e) => OnEditorEvent(docView, false), out Action u3);
            s.UnhookDocView = () => { u1?.Invoke(); u2?.Invoke(); u3?.Invoke(); };
            if (Interlocked.Exchange(ref _hookLogged, 1) == 0) Log.Info("editor-events\t" + t.FullName + "\t" + r);
        }

        private static int _hookLogged;

        /// <summary>Raising thread (UI in SPIKE-003). Never block; reads happen on the UI thread.</summary>
        private void OnEditorEvent(object docView, bool disconnect)
        {
            try
            {
                if (ThreadHelper.CheckAccess()) { OnEditorEventUi(docView, disconnect); return; }
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = _jtf.RunAsync(async () =>
                {
                    await _jtf.SwitchToMainThreadAsync();
                    OnEditorEventUi(docView, disconnect);
                });
#pragma warning restore VSSDK007
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnEditorEvent", ex);
            }
        }

        private void OnEditorEventUi(object docView, bool disconnect)
        {
            try
            {
                if (!_byDocView.TryGetValue(docView, out ViewSession s)) return;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                Read(s, FactSource.EditorEvent, disconnect);
                UiStallWatch.Check("connection-read", t0);
                // After an execute the editor raises ConnectionChanged when it finishes (DoExecutionCompletedProcessing).
                ExecutedBatch pending = Interlocked.Exchange(ref s.PendingBatch, null);
                if (pending != null && !disconnect) NotifyExecutedLater(s, pending, 0);
                StatusPresenter.Instance?.UpdateNow();
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnEditorEventUi", ex);
            }
        }

        // ------------------------------------------------------------------ ISqlEditorService (reflection; may be absent on 22.3)

        private string BindService()
        {
            try
            {
                Type iface = Reflect.FindLoadedType("SqlWorkbench.Interfaces", VsIntegrationNs + "ISqlEditorService");
                Type sType = Reflect.FindLoadedType("SqlWorkbench.Interfaces", VsIntegrationNs + "SSqlEditorService");
                object svc = sType != null ? Package.GetGlobalService(sType) : null;
                if (svc == null && iface != null) svc = Package.GetGlobalService(iface);
                if (svc == null || iface == null || !iface.IsInstanceOfType(svc)) return "service=absent(poll+editor events)";
                return "service=" + Reflect.TrySubscribe(iface, svc, "ConnectionChanged", (o, e) => OnServiceEvent(e, false), out _) + "," +
                       Reflect.TrySubscribe(iface, svc, "ConnectionDisconnected", (o, e) => OnServiceEvent(e, true), out _);
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.BindService", ex);
                return "service=failed";
            }
        }

        /// <summary>Fires on window open and tab switches too (SPIKE-003); the tracker ignores unchanged keys.</summary>
        private void OnServiceEvent(object args, bool disconnect)
        {
            try
            {
                string moniker = Reflect.Get(args, "EditorMoniker") as string;
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = _jtf.RunAsync(async () =>
                {
                    try
                    {
                        await _jtf.SwitchToMainThreadAsync();
                        ViewSession target = null;
                        if (!string.IsNullOrEmpty(moniker))
                        {
                            foreach (var s in IntelisRuntime.Sessions.Keys)
                                if (s.DocView != null && string.Equals(Reflect.Get(s.DocView, "Moniker") as string, moniker, StringComparison.OrdinalIgnoreCase)) { target = s; break; }
                        }

                        target = target ?? _active;
                        if (target?.DocView == null) return; // only frame-keyed reads (F3)
                        Read(target, FactSource.ServiceEvent, disconnect);
                        StatusPresenter.Instance?.UpdateNow();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("ConnectionBridge.OnServiceEventUi", ex);
                    }
                });
#pragma warning restore VSSDK007
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnServiceEvent", ex);
            }
        }

        // ------------------------------------------------------------------ Query.Execute → NotifyExecuted

        private string BindExecute()
        {
            try
            {
                var dte = Package.GetGlobalService(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
                if (dte == null) return "execute=no-dte";
                _execEvents = dte.Events.get_CommandEvents(SqlEditorCmdSet, QueryExecuteId);
                _execEvents.BeforeExecute += OnBeforeExecute;
                return "execute=ok";
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.BindExecute", ex);
                return "execute=failed";
            }
        }

        /// <summary>UI thread. Captures the immutable snapshot and selection only; the text is built off the UI thread.</summary>
        private void OnBeforeExecute(string guid, int id, object customIn, object customOut, ref bool cancelDefault)
        {
            try
            {
                ViewSession s = _active;
                if (!IntelisRuntime.Enabled || s == null || s.View.IsClosed) return;
                var batch = new ExecutedBatch(s.View.TextSnapshot, s.View.Selection.IsEmpty ? null : s.View.Selection.SelectedSpans);
                Volatile.Write(ref s.PendingBatch, batch);
                foreach (int d in ExecuteNotifyDelaysMs) NotifyExecutedLater(s, batch, d);
            }
            catch (Exception ex)
            {
                Log.Error("ConnectionBridge.OnBeforeExecute", ex);
            }
        }

        private static void NotifyExecutedLater(ViewSession s, ExecutedBatch batch, int delayMs)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    if (delayMs > 0) await Task.Delay(delayMs).ConfigureAwait(false);
                    if (s.View.IsClosed || !IntelisRuntime.Enabled) return;
                    IntelisRuntime.Tracker?.NotifyExecuted(s.FrameId, batch.Text); // DDL check and reload are in Metadata
                }
                catch (Exception ex)
                {
                    Log.Error("ConnectionBridge.NotifyExecuted", ex);
                }
            });
        }
    }

    /// <summary>The text an execute ran: the selection if any, else the whole buffer, from an immutable snapshot.</summary>
    internal sealed class ExecutedBatch
    {
        private readonly ITextSnapshot _snapshot;
        private readonly NormalizedSnapshotSpanCollection _selection;
        private string _text;

        public ExecutedBatch(ITextSnapshot snapshot, NormalizedSnapshotSpanCollection selection)
        {
            _snapshot = snapshot;
            _selection = selection;
        }

        /// <summary>Any thread; built once.</summary>
        public string Text => LazyInitializer.EnsureInitialized(ref _text, Build);

        private string Build()
        {
            if (_selection == null || _selection.Count == 0) return _snapshot.GetText();
            var sb = new StringBuilder();
            foreach (SnapshotSpan span in _selection) sb.Append(span.GetText()).Append('\n');
            return sb.ToString();
        }
    }
}
