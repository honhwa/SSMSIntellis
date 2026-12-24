using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Connection
{
    /// <summary>
    /// SPIKE-003 detector. Three detection classes are tracked independently per window so their latency can be compared:
    ///   event     = reads caused by an SSMS event (ISqlEditorService, per-editor control events, GenericUtilityView)
    ///   poll      = the Phase 3 fallback: focus change (IVsSelectionEvents) and DTE command AfterExecute (+ deferred re-reads)
    ///   heartbeat = 500 ms UI-thread read, change-only; the ground truth for staleness of the other two classes
    /// Every read runs on the UI thread and is timed. No I/O and no SQL anywhere (log lines are queued).
    /// </summary>
    internal sealed class ConnectionMonitor : IVsSelectionEvents, IDisposable
    {
        private static readonly int[] DeferredMs = { 250, 1000, 3000 };
        private const string VsStd2K = "{1496A94A-9895-11D0-A88B-00C04FD7B397}";
        private const string VsIntegrationNs = "Microsoft.SqlServer.Management.UI.VSIntegration.";

        private readonly AsyncPackage _package;
        private readonly JoinableTaskFactory _jtf;
        private readonly ConnectionReader _reader = new ConnectionReader();
        private readonly Dictionary<string, Dictionary<string, DetectState>> _state = new Dictionary<string, Dictionary<string, DetectState>>(StringComparer.Ordinal);
        private readonly ConditionalWeakTable<object, object> _hookedDocViews = new ConditionalWeakTable<object, object>();
        private readonly Dictionary<string, string> _commandNames = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, DateTime> _commandLastPoll = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        private IVsMonitorSelection _monSel;
        private IVsUIShell _uiShell;
        private DTE2 _dte;
        private CommandEvents _commandEvents; // rooted, or the COM sink is collected
        private uint _selCookie;
        private System.Threading.Timer _heartbeat;
        private int _heartbeatPending;
        private long _heartbeatTicks;
        private DateTime _lastProbeUtc = DateTime.MinValue;
        private long _skippedStd2K;
        private long _skippedComboQueries;
        private bool _disposed;

        private sealed class DetectState
        {
            public string Key;
            public DateTime SinceUtc;
            public string Trigger;
        }

        private ConnectionMonitor(AsyncPackage package)
        {
            _package = package;
            _jtf = package.JoinableTaskFactory;
        }

        public static ConnectionMonitor Start(AsyncPackage package, IVsMonitorSelection monSel, IVsUIShell uiShell, DTE2 dte)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var m = new ConnectionMonitor(package) { _monSel = monSel, _uiShell = uiShell, _dte = dte };
            m.StartCore();
            return m;
        }

        private void StartCore()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            _reader.Initialize();

            // E1: ISqlEditorService events (SqlWorkbench.Interfaces type, bound by reflection because 22.3 may not have it).
            var svcType = _reader.SqlEditorServiceInterface;
            var svc = _reader.SqlEditorService;
            string e1 = svc == null
                ? "ISqlEditorService=<no instance>"
                : EventHooks.TrySubscribe(svcType, svc, "ConnectionChanged", "svc.ConnectionChanged", OnSsmsEvent) + "\t" +
                  EventHooks.TrySubscribe(svcType, svc, "ConnectionDisconnected", "svc.ConnectionDisconnected", OnSsmsEvent) + "\t" +
                  EventHooks.TrySubscribe(svcType, svc, "CaptionChanged", "svc.CaptionChanged", OnSsmsEvent);

            // E3: static GenericUtilityView.ActiveEditorHandleChanged (SqlPackageBase).
            var guv = Reflect.FindLoadedType("SqlPackageBase", VsIntegrationNs + "GenericUtilityView");
            string e3 = EventHooks.TrySubscribe(guv, null, "ActiveEditorHandleChanged", "guv.ActiveEditorHandleChanged", OnSsmsEvent);

            // E4: selection events (focus).
            string e4;
            if (_monSel != null && _monSel.AdviseSelectionEvents(this, out _selCookie) == VSConstants.S_OK) e4 = "selectionEvents=ok";
            else e4 = "selectionEvents=<failed>";

            // E5: DTE command events, all commands.
            string e5;
            try
            {
                _commandEvents = _dte?.Events.CommandEvents;
                if (_commandEvents != null)
                {
                    _commandEvents.AfterExecute += OnAfterExecute;
                    e5 = "dteCommandEvents=ok";
                }
                else e5 = "dteCommandEvents=<no dte>";
            }
            catch (Exception ex) { e5 = "dteCommandEvents=<failed " + ex.GetType().Name + ">"; }

            SpikeLog.Write("subscribed", e1 + "\t" + e3 + "\t" + e4 + "\t" + e5);

            _heartbeat = new System.Threading.Timer(OnHeartbeatTimer, null, 2000, 500);
            Poll("poll", "startup", DateTime.UtcNow, full: true);
        }

        // ------------------------------------------------------------------ event entry points

        /// <summary>Any SSMS event (E1/E2/E3). Runs on the raising thread.</summary>
        private void OnSsmsEvent(string source, object[] args)
        {
            try
            {
                var now = DateTime.UtcNow;
                object sender = args.Length > 0 ? args[0] : null;
                object e = args.Length > 1 ? args[1] : null;
                string moniker = Reflect.Get(e, "EditorMoniker") as string;
                string caption = Reflect.Get(e, "NewOwnerCaption") as string;
                SpikeLog.Write("event",
                    "source=" + source + "\tsenderType=" + (sender?.GetType().FullName ?? "<null>") +
                    "\targsType=" + (e?.GetType().FullName ?? "<null>") +
                    "\teditorMoniker=" + (moniker ?? "<n/a>") + (caption != null ? "\tnewCaption=" + caption : "") +
                    "\tuiThread=" + (ThreadHelper.CheckAccess() ? "1" : "0"));

#pragma warning disable VSTHRD010 // guarded by CheckAccess; Enqueue itself is thread-agnostic
                // Inline read (state at raise time) only when already on the UI thread; never block a background raiser.
                if (ThreadHelper.CheckAccess()) Poll("event-inline", source, now, full: false);

                Enqueue("event", source, now, full: true, delayMs: 0);
                foreach (var d in DeferredMs) Enqueue("event", source + "+" + d + "ms", now, full: false, delayMs: d);
#pragma warning restore VSTHRD010
            }
            catch (Exception ex)
            {
                Guard.Report("OnSsmsEvent(" + source + ")", ex);
            }
        }

        public int OnElementValueChanged(uint elementid, object varValueOld, object varValueNew)
        {
            try
            {
                if (elementid == (uint)VSConstants.VSSELELEMID.SEID_DocumentFrame || elementid == (uint)VSConstants.VSSELELEMID.SEID_WindowFrame)
                {
                    string trigger = elementid == (uint)VSConstants.VSSELELEMID.SEID_DocumentFrame ? "focus:DocumentFrame" : "focus:WindowFrame";
#pragma warning disable VSTHRD010 // Enqueue is thread-agnostic
                    Enqueue("poll", trigger, DateTime.UtcNow, full: true, delayMs: 0);
#pragma warning restore VSTHRD010
                }
            }
            catch (Exception ex)
            {
                Guard.Report("OnElementValueChanged", ex);
            }
            return VSConstants.S_OK;
        }

        public int OnSelectionChanged(IVsHierarchy pHierOld, uint itemidOld, IVsMultiItemSelect pMISOld, ISelectionContainer pSCOld,
                                      IVsHierarchy pHierNew, uint itemidNew, IVsMultiItemSelect pMISNew, ISelectionContainer pSCNew) => VSConstants.S_OK;

        public int OnCmdUIContextChanged(uint dwCmdUICookie, int fActive) => VSConstants.S_OK;

        private void OnAfterExecute(string guid, int id, object customIn, object customOut)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (string.Equals(guid, VsStd2K, StringComparison.OrdinalIgnoreCase)) { _skippedStd2K++; return; }

                // Combo "get current value / get list" executions pass CustomIn=null and receive CustomOut; they run on idle.
                // Count them but don't log or poll. A real combo selection passes CustomIn (the chosen item).
                if (customIn == null && customOut != null) { _skippedComboQueries++; return; }

                var now = DateTime.UtcNow;
                string cmdKey = guid + ":" + id;
                string name = CommandName(guid, id, cmdKey);

                // Rate limit per command (combo boxes are executed on idle to refresh their text).
                if (_commandLastPoll.TryGetValue(cmdKey, out var last) && (now - last).TotalMilliseconds < 500) return;
                _commandLastPoll[cmdKey] = now;

                string inDesc = customIn == null ? "<null>" : customIn.GetType().Name;
                if (customIn is string s)
                    inDesc = name.IndexOf("Database", StringComparison.OrdinalIgnoreCase) >= 0 ? "string:" + s : "string<len " + s.Length + ">";
                SpikeLog.Write("command", "name=" + name + "\tguid=" + guid + "\tid=" + id + "\tin=" + inDesc +
                                          "\tout=" + (customOut == null ? "<null>" : customOut.GetType().Name) + "\tskippedStd2K=" + _skippedStd2K +
                                          "\tskippedComboQueries=" + _skippedComboQueries);

                string trigger = "exec:" + (name.Length > 0 ? name : cmdKey);
                Enqueue("poll", trigger, now, full: true, delayMs: 0);
                foreach (var d in DeferredMs) Enqueue("poll", trigger + "+" + d + "ms", now, full: false, delayMs: d);
            }
            catch (Exception ex)
            {
                Guard.Report("OnAfterExecute", ex);
            }
        }

        private string CommandName(string guid, int id, string cmdKey)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_commandNames.TryGetValue(cmdKey, out var n)) return n;
            try { n = _dte?.Commands.Item(guid, id)?.Name ?? ""; }
            catch { n = ""; }
            _commandNames[cmdKey] = n;
            return n;
        }

        private void OnHeartbeatTimer(object state)
        {
            // Timer thread: never touch SSMS here, only schedule onto the UI thread. Skip if the previous tick is still queued.
            if (_disposed || Interlocked.CompareExchange(ref _heartbeatPending, 1, 0) != 0) return;
            var queuedUtc = DateTime.UtcNow;
            _ = _jtf.RunAsync(async () =>
            {
                try
                {
                    await _jtf.SwitchToMainThreadAsync(_package.DisposalToken);
                    long tick = Interlocked.Increment(ref _heartbeatTicks);
                    Poll("heartbeat", "tick", queuedUtc, full: false);
                    if (tick % 4 == 0) PollAllFrames(queuedUtc);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Guard.Report("Heartbeat", ex); }
                finally { Interlocked.Exchange(ref _heartbeatPending, 0); }
            });
        }

        private void Enqueue(string cls, string trigger, DateTime triggerUtc, bool full, int delayMs)
        {
            if (_disposed) return;
            _ = _jtf.RunAsync(async () =>
            {
                try
                {
                    if (delayMs > 0) await Task.Delay(delayMs, _package.DisposalToken).ConfigureAwait(false);
                    await _jtf.SwitchToMainThreadAsync(alwaysYield: true, _package.DisposalToken);
                    Poll(cls, trigger, triggerUtc, full);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Guard.Report("Enqueue(" + cls + "," + trigger + ")", ex); }
            });
        }

        // ------------------------------------------------------------------ reads

        private void Poll(string cls, string trigger, DateTime triggerUtc, bool full)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            try
            {
                var sw = Stopwatch.StartNew();
                var frame = ConnectionReader.ActiveDocumentFrame(_monSel);
                string frameMk = ConnectionReader.FrameMoniker(frame);
                object docView = ConnectionReader.FrameDocView(frame);
                double tFrame = sw.Elapsed.TotalMilliseconds;

                // A: ServiceCache.ScriptFactory.CurrentlyActiveWndConnectionInfo.UIConnectionInfo
                string detailA; object uA; string errA = null;
                try { uA = _reader.ReadActiveUici(out detailA); }
                catch (Exception ex) { uA = null; detailA = null; errA = ex.GetType().Name + ": " + ex.Message; }
                double tA = sw.Elapsed.TotalMilliseconds;
                var sA = errA != null ? new ConnSnapshot { State = "err", Error = errA } : _reader.Snapshot(uA, full);
                double tSnapA = sw.Elapsed.TotalMilliseconds;

                // C: frame docView .Connection
                string detailC; object uC;
                try { uC = ConnectionReader.ReadDocViewUici(docView, out detailC); }
                catch (Exception ex) { uC = null; detailC = "err=" + ex.GetType().Name + ": " + ex.Message; }
                var sC = _reader.Snapshot(uC, false);
                double tC = sw.Elapsed.TotalMilliseconds;

                // D: ISqlEditorService by editor moniker
                string editorMk = Reflect.Get(docView, "Moniker") as string;
                object uD = null; string errD = null;
                try { uD = _reader.ReadServiceUici(editorMk ?? frameMk); }
                catch (Exception ex) { errD = ex.GetType().Name + ": " + ex.Message; }
                var sD = errD != null ? new ConnSnapshot { State = "err", Error = errD } : _reader.Snapshot(uD, false);
                double tD = sw.Elapsed.TotalMilliseconds;

                string windowKey = editorMk ?? frameMk ?? "<no-document-frame>";
                bool changed = Detect(cls, windowKey, sA.Key, trigger, triggerUtc, out DetectState prev);

                if (docView != null) HookDocView(docView, windowKey);

                bool logRead = cls != "heartbeat" || changed;
                if (logRead)
                {
                    string svcActive = null;
                    if (cls != "heartbeat") { try { svcActive = _reader.ReadServiceActiveMoniker(); } catch (Exception ex) { svcActive = "<err " + ex.GetType().Name + ">"; } }

                    string typedB = "";
                    if (cls != "heartbeat")
                    {
                        try
                        {
                            object uB = _reader.ReadActiveUiciTyped(out _);
                            typedB = "\tB.sameObject=" + (ReferenceEquals(uA, uB) ? "1" : "0") + "\tB.key=" + _reader.Snapshot(uB, false).Key;
                        }
                        catch (Exception ex) { typedB = "\tB.err=" + ex.GetType().Name; }
                    }

                    SpikeLog.Write("read",
                        "class=" + cls + "\ttrigger=" + trigger + "\ttriggerAgeMs=" + (DateTime.UtcNow - triggerUtc).TotalMilliseconds.ToString("0") +
                        "\twindow=" + windowKey + "\tframeMk=" + (frameMk ?? "<null>") +
                        "\tA." + sA + (detailA != null ? "\tA." + detailA : "") +
                        "\tC.key=" + sC.Key + "\tC." + (detailC ?? "") +
                        "\tD.key=" + sD.Key + (svcActive != null ? "\tD.activeMoniker=" + svcActive : "") + typedB +
                        "\tA==C=" + (sA.Key == sC.Key ? "1" : "0") + "\tA==D=" + (sA.Key == sD.Key ? "1" : "0") +
                        "\tcostMs=frame:" + tFrame.ToString("0.000") + ",A:" + (tA - tFrame).ToString("0.000") +
                        ",snapA:" + (tSnapA - tA).ToString("0.000") + ",C:" + (tC - tSnapA).ToString("0.000") + ",D:" + (tD - tC).ToString("0.000") +
                        "\tchanged=" + (changed ? "1" : "0"));
                }

                if (changed)
                {
                    SpikeLog.Write("detect",
                        "class=" + cls + "\twindow=" + windowKey + "\tkey=" + sA.Key + "\tprev=" + (prev?.Key ?? "<first>") +
                        "\ttrigger=" + trigger + "\ttriggerAgeMs=" + (DateTime.UtcNow - triggerUtc).TotalMilliseconds.ToString("0") +
                        "\tprevTrigger=" + (prev?.Trigger ?? "") + "\tprevAgeMs=" + (prev != null ? (DateTime.UtcNow - prev.SinceUtc).TotalMilliseconds.ToString("0") : ""));

                    if (sA.State == "ok" && (DateTime.UtcNow - _lastProbeUtc).TotalSeconds >= 30)
                    {
                        _lastProbeUtc = DateTime.UtcNow;
                        ProbeOffUiThread(uA, docView, editorMk);
                    }
                }
            }
            catch (Exception ex)
            {
                Guard.Report("Poll(" + cls + "," + trigger + ")", ex);
            }
        }

        private bool Detect(string cls, string windowKey, string key, string trigger, DateTime triggerUtc, out DetectState prev)
        {
            if (!_state.TryGetValue(cls, out var perWindow))
            {
                perWindow = new Dictionary<string, DetectState>(StringComparer.Ordinal);
                _state[cls] = perWindow;
            }
            perWindow.TryGetValue(windowKey, out prev);
            if (prev != null && string.Equals(prev.Key, key, StringComparison.Ordinal)) return false;
            perWindow[windowKey] = new DetectState { Key = key, SinceUtc = DateTime.UtcNow, Trigger = trigger };
            return true;
        }

        /// <summary>Per-window map for non-active windows: every open document frame -> docView.Connection key (change-only).</summary>
        private void PollAllFrames(DateTime triggerUtc)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_uiShell == null || _uiShell.GetDocumentWindowEnum(out IEnumWindowFrames en) != VSConstants.S_OK || en == null) return;
            var sw = Stopwatch.StartNew();
            var frames = new IVsWindowFrame[1];
            int count = 0;
            while (en.Next(1, frames, out uint fetched) == VSConstants.S_OK && fetched == 1)
            {
                count++;
                object docView = ConnectionReader.FrameDocView(frames[0]);
                string mk = Reflect.Get(docView, "Moniker") as string ?? ConnectionReader.FrameMoniker(frames[0]) ?? "<null>";
                object u;
                try { u = ConnectionReader.ReadDocViewUici(docView, out _); } catch { u = null; }
                var s = _reader.Snapshot(u, false);
                if (Detect("heartbeat-frames", mk, s.Key, "enum", triggerUtc, out DetectState prev))
                {
                    SpikeLog.Write("frame-map", "window=" + mk + "\tdocViewType=" + (docView?.GetType().FullName ?? "<null>") +
                                                "\tkey=" + s.Key + "\tprev=" + (prev?.Key ?? "<first>"));
                }
                if (docView != null) HookDocView(docView, mk);
            }
            if (_heartbeatTicks % 40 == 0)
                SpikeLog.Write("frame-enum-cost", "frames=" + count + "\tms=" + sw.Elapsed.TotalMilliseconds.ToString("0.000"));
        }

        /// <summary>E2: per-editor control events (SqlEditors internal type). Once per docView instance.</summary>
        private void HookDocView(object docView, string windowKey)
        {
            if (_hookedDocViews.TryGetValue(docView, out _)) return;
            _hookedDocViews.Add(docView, new object());
            var t = docView.GetType();
            string r = EventHooks.TrySubscribe(t, docView, "ConnectionChanged", "editor.ConnectionChanged", OnSsmsEvent) + "\t" +
                       EventHooks.TrySubscribe(t, docView, "ConnectionDisconnected", "editor.ConnectionDisconnected", OnSsmsEvent) + "\t" +
                       EventHooks.TrySubscribe(t, docView, "NewConnectionForScript", "editor.NewConnectionForScript", OnSsmsEvent);
            SpikeLog.Write("editor-hooked", "window=" + windowKey + "\tdocViewType=" + t.FullName + "\t" + r);
        }

        /// <summary>
        /// Thread-affinity probe: repeat the reads from a thread-pool thread and record success/exception and cost.
        /// Diagnostic only; results go to the spike log, not ActivityLog.
        /// </summary>
        private void ProbeOffUiThread(object uici, object docView, string editorMoniker)
        {
            _ = Task.Run(() =>
            {
                string Time(string label, Func<object> f)
                {
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        var v = f();
                        return label + "=ok(" + sw.Elapsed.TotalMilliseconds.ToString("0.000") + "ms," + (v == null ? "null" : "value") + ")";
                    }
                    catch (Exception ex)
                    {
                        var inner = ex is System.Reflection.TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                        return label + "=<" + inner.GetType().Name + " " + sw.Elapsed.TotalMilliseconds.ToString("0.000") + "ms>";
                    }
                }

                try
                {
                    string r =
                        Time("uici.ServerName", () => Reflect.Get(uici, "ServerName")) + "\t" +
                        Time("uici.AuthenticationType", () => Reflect.Get(uici, "AuthenticationType")) + "\t" +
                        Time("uici.AdvancedOptions.DATABASE", () => (Reflect.Get(uici, "AdvancedOptions") as System.Collections.Specialized.NameValueCollection)?["DATABASE"]) + "\t" +
                        Time("uici.Password.Length", () => (Reflect.Get(uici, "Password") as string)?.Length) + "\t" +
                        Time("docView.Connection", () => Reflect.Get(docView, "Connection")) + "\t" +
                        Time("svc.GetUIConnectionInfoForSpecificQueryEditor", () => _reader.ReadServiceUici(editorMoniker)) + "\t" +
                        Time("A.ServiceCache.chain", () => _reader.ReadActiveUici(out _)) + "\t" +
                        Time("B.typed.chain", () => _reader.ReadActiveUiciTyped(out _)) + "\t" +
#pragma warning disable VSTHRD010 // deliberate off-UI probe (guard=bypassed)
                        Time("frame.ActiveDocumentFrame", () => ConnectionReader.ActiveDocumentFrame(_monSel, assertUi: false)) + "\t" +
                        Time("frame.Moniker+DocView", () =>
                        {
                            var f = ConnectionReader.ActiveDocumentFrame(_monSel, assertUi: false);
                            ConnectionReader.FrameMoniker(f, assertUi: false);
                            return ConnectionReader.FrameDocView(f, assertUi: false);
                        });
#pragma warning restore VSTHRD010
                    // guard=bypassed: none of these reads runs our ThrowIfNotOnUIThread, so any exception is SSMS/COM behavior.
                    SpikeLog.Write("thread-probe", "guard=bypassed\tuiThread=" + (ThreadHelper.CheckAccess() ? "1" : "0") + "\t" + r);
                }
                catch (Exception ex)
                {
                    SpikeLog.Write("thread-probe", "guard=bypassed\tfailed=" + ex.GetType().Name);
                }
            });
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                _heartbeat?.Dispose();
#pragma warning disable VSTHRD010 // guarded by CheckAccess
                if (ThreadHelper.CheckAccess())
                {
                    if (_selCookie != 0) _monSel?.UnadviseSelectionEvents(_selCookie);
                    if (_commandEvents != null) _commandEvents.AfterExecute -= OnAfterExecute;
                }
#pragma warning restore VSTHRD010
            }
            catch
            {
                // shutdown: never throw
            }
        }
    }
}
