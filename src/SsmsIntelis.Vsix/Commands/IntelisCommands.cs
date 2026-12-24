using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using SsmsIntelis.Host.Options;
using SsmsIntelis.Vsix.Connection;
using SsmsIntelis.Vsix.Infrastructure;
using SsmsIntelis.Vsix.Options;

// VSTHRD010: menu command handlers run on the UI thread.
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix.Commands
{
    /// <summary>
    /// Tools > SSMS Intelis > Refresh suggestions (Ctrl+Shift+Alt+D) and Enable suggestions (Ctrl+Shift+Alt+E, checked), D-027;
    /// Clear usage history (PH4-USAGE-B, no key binding).
    /// Both work from the menu even when another extension owns the chord; a conflict is logged once.
    /// </summary>
    internal static class IntelisCommands
    {
        public const int CmdRefreshSuggestions = 0x0110;
        public const int CmdToggleSuggestions = 0x0120;
        public const int CmdClearUsage = 0x0130;

        private static int _conflictChecked;

        public static void Register(OleMenuCommandService mcs, Func<GeneralOptionsPage> page, AsyncPackage package)
        {
            mcs.AddCommand(new OleMenuCommand((s, e) => ClearUsage(package), new CommandID(DiagnosticsCommand.CommandSet, CmdClearUsage)));
            mcs.AddCommand(new OleMenuCommand((s, e) => Refresh(), new CommandID(DiagnosticsCommand.CommandSet, CmdRefreshSuggestions)));

            var toggle = new OleMenuCommand((s, e) => Toggle(page), new CommandID(DiagnosticsCommand.CommandSet, CmdToggleSuggestions));
            toggle.BeforeQueryStatus += (s, e) =>
            {
                try { ((OleMenuCommand)s).Checked = IntelisRuntime.Options.Enabled; }
                catch (Exception ex) { Log.Error("IntelisCommands.QueryStatus", ex); }
            };
            mcs.AddCommand(toggle);
        }

        /// <summary>The user's "refresh cache" button: reload the focused window's metadata (ConnectionTracker.Refresh).</summary>
        private static void Refresh()
        {
            try
            {
                var s = ConnectionBridge.Instance?.Active;
                var tracker = IntelisRuntime.Tracker;
                if (s == null || tracker == null || !IntelisRuntime.Enabled) return;
                var status = tracker.Refresh(s.FrameId);
                Log.Info("refresh\t" + s.FrameId + "\t" + status.Kind);
                StatusPresenter.Instance?.UpdateNow();
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.Refresh", ex);
            }
        }

        private const string ClearUsagePrompt = "Clear the most-picked history for all servers and databases? This cannot be undone.";

        /// <summary>
        /// Tools > SSMS Intelis > Clear usage history: Yes/No confirmation (default No) on the UI thread, then UsageStore.Clear()
        /// (memory and files) on the thread pool, one INFO line and a status bar message.
        /// </summary>
        private static void ClearUsage(AsyncPackage package)
        {
            try
            {
                int answer = VsShellUtilities.ShowMessageBox(package, ClearUsagePrompt, "SSMSIntellis",
                    Microsoft.VisualStudio.Shell.Interop.OLEMSGICON.OLEMSGICON_QUERY,
                    Microsoft.VisualStudio.Shell.Interop.OLEMSGBUTTON.OLEMSGBUTTON_YESNO,
                    Microsoft.VisualStudio.Shell.Interop.OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_SECOND);
                if (answer != (int)Microsoft.VisualStudio.VSConstants.MessageBoxResult.IDYES) return;
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = package.JoinableTaskFactory.RunAsync(() => ClearUsageAsync(package));
#pragma warning restore VSSDK007
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.ClearUsage", ex);
            }
        }

        private static async System.Threading.Tasks.Task ClearUsageAsync(AsyncPackage package)
        {
            try
            {
                await System.Threading.Tasks.TaskScheduler.Default;
                var store = IntelisRuntime.Usage;
                if (store != null) store.Clear();
                else using (var files = new SsmsIntelis.Host.Usage.UsageStore(log: m => Log.Info(m))) files.Clear(); // disabled package: files only
                Log.Info("usage-cleared");
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.ClearUsage(bg)", ex);
                return;
            }

            try
            {
                object svc = await package.GetServiceAsync(typeof(Microsoft.VisualStudio.Shell.Interop.SVsStatusbar));
                await package.JoinableTaskFactory.SwitchToMainThreadAsync();
                (svc as Microsoft.VisualStudio.Shell.Interop.IVsStatusbar)?.SetText("SSMSIntellis: usage history cleared");
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.ClearUsage.Status", ex);
            }
        }

        /// <summary>Live on/off (P-22): persisted in our options page, applied without restart.</summary>
        private static void Toggle(Func<GeneralOptionsPage> pageAccessor)
        {
            try
            {
                bool on = !IntelisRuntime.Options.Enabled;
                var page = pageAccessor();
                if (page != null)
                {
                    page.Enabled = on;
                    page.SaveSettingsToStorage();
                }

                if (!on)
                {
                    // Close our open list so the editor is left exactly as without us.
                    var view = ConnectionBridge.Instance?.Active?.View;
                    if (view != null) IntelisRuntime.Broker?.GetSession(view)?.Dismiss();
                }

                IntelisRuntime.SetOptions(IntelisRuntime.Options.WithEnabled(on));
                Log.Info("suggestions\t" + (on ? "on" : "off"));
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.Toggle", ex);
            }
        }

        /// <summary>D-027 default chords (scope Global). Kept in one place for the conflict scan and the docs.</summary>
        public const string RefreshChord = "Ctrl+Shift+Alt+D";
        public const string ToggleChord = "Ctrl+Shift+Alt+E";

        private const string BindingHint = "assign it in Tools > Options > Environment > Keyboard (command SsmsIntelis.EnableSuggestions / SsmsIntelis.RefreshSuggestions)";

        /// <summary>
        /// Once per session: logs every other command whose binding takes one of our chords (Host Chords.Blocks), the
        /// user's saved shortcuts that take one (CurrentSettings.vssettings &lt;UserShortcuts&gt;, J1: VS keeps them even
        /// for commands that do not exist and they beat our default binding), our own command if it lost its binding
        /// (with its actual bindings and a fix hint), and the probe chords nobody uses (<c>chord-free</c>, also in Write
        /// diagnostics). DTE runs on the UI thread in small batches; the settings file is read on a background thread.
        /// The menu items work either way.
        /// </summary>
        public static async System.Threading.Tasks.Task CheckChordsAsync(Microsoft.VisualStudio.Threading.JoinableTaskFactory jtf)
        {
            if (Interlocked.Exchange(ref _conflictChecked, 1) != 0) return;
            try
            {
                await System.Threading.Tasks.Task.Delay(15000).ConfigureAwait(false); // after startup settles
                await jtf.SwitchToMainThreadAsync();
                var dte = Package.GetGlobalService(typeof(EnvDTE.DTE)) as EnvDTE.DTE;
                if (dte == null) return;
                string settingsPath = CurrentSettingsPath(dte);
                string ours = "{" + DiagnosticsCommand.CommandSet.ToString("D") + "}";
                string refreshN = Chords.Normalize(RefreshChord), toggleN = Chords.Normalize(ToggleChord);
                bool refreshBound = false, toggleBound = false;
                var refreshActual = new List<string>();
                var toggleActual = new List<string>();
                int seen = 0, conflicts = 0;
                var others = new List<string>(4096);
                foreach (EnvDTE.Command cmd in dte.Commands)
                {
                    if (++seen % 200 == 0) await System.Threading.Tasks.Task.Yield(); // keep the UI responsive
                    object[] bindings;
                    try { bindings = cmd.Bindings as object[]; } catch { continue; }
                    if (bindings == null || bindings.Length == 0) continue;
                    bool isOurs = string.Equals(cmd.Guid, ours, StringComparison.OrdinalIgnoreCase);
                    foreach (object b in bindings)
                    {
                        if (!(b is string sb)) continue;
                        if (isOurs)
                        {
                            Chords.Split(sb, out _, out string keys);
                            string n = Chords.Normalize(keys);
                            if (cmd.ID == CmdRefreshSuggestions) { refreshActual.Add(sb); if (n == refreshN) refreshBound = true; }
                            if (cmd.ID == CmdToggleSuggestions) { toggleActual.Add(sb); if (n == toggleN) toggleBound = true; }
                            continue;
                        }

                        others.Add(sb);
                        string chord = Chords.Blocks(sb, RefreshChord) ? RefreshChord : Chords.Blocks(sb, ToggleChord) ? ToggleChord : null;
                        if (chord == null) continue;
                        conflicts++;
                        Log.Info("chord-conflict\t" + chord + "\townedBy=" + SafeName(cmd) + "\tbinding=" + sb + "\tmenu item still works");
                    }
                }

                // Background: read the user's saved shortcuts (no UI-thread disk I/O).
                await System.Threading.Tasks.TaskScheduler.Default;
                var user = ReadUserShortcuts(settingsPath);
                foreach (var kv in user)
                {
                    if (kv.Key.StartsWith("-", StringComparison.Ordinal) || kv.Key.IndexOf("SsmsIntelis", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    others.Add(kv.Value);
                    string chord = Chords.Blocks(kv.Value, RefreshChord) ? RefreshChord : Chords.Blocks(kv.Value, ToggleChord) ? ToggleChord : null;
                    if (chord == null) continue;
                    conflicts++;
                    Log.Info("chord-conflict\t" + chord + "\tuserShortcut=" + kv.Key + "\tbinding=" + kv.Value + "\tsaved in CurrentSettings.vssettings; it wins over our default");
                }

                if (!refreshBound) Log.Info("chord-conflict\t" + RefreshChord + "\tnot bound to Refresh suggestions\tactual=" + Actual(refreshActual) + "\thint=" + BindingHint);
                if (!toggleBound) Log.Info("chord-conflict\t" + ToggleChord + "\tnot bound to Enable suggestions\tactual=" + Actual(toggleActual) + "\thint=" + BindingHint);
                Log.Info("chord-check\tcommands=" + seen + "\tuserShortcuts=" + user.Count + "\tconflicts=" + conflicts);
                IntelisRuntime.FreeChords = string.Join(" | ", Chords.Free(others, Chords.Candidates()));
                Log.Info("chord-free\t" + IntelisRuntime.FreeChords);
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.CheckChords", ex);
            }
        }

        private static string Actual(List<string> bindings) => bindings.Count == 0 ? "(none)" : string.Join(" | ", bindings);

        /// <summary>UI thread. The auto-save settings file (Import and Export Settings), else the default under the local app data dir.</summary>
        private static string CurrentSettingsPath(EnvDTE.DTE dte)
        {
            try
            {
                object v = dte.get_Properties("Environment", "ImportandExportSettings").Item("AutoSaveFile").Value;
                if (v is string p && p.Length > 0) return Environment.ExpandEnvironmentVariables(p);
            }
            catch (Exception)
            {
                // property page not available in this shell: fall back below
            }

            try
            {
                if (Package.GetGlobalService(typeof(Microsoft.VisualStudio.Shell.Interop.SVsShell)) is Microsoft.VisualStudio.Shell.Interop.IVsShell shell
                    && shell.GetProperty((int)Microsoft.VisualStudio.Shell.Interop.__VSSPROPID4.VSSPROPID_LocalAppDataDir, out object dir) == 0
                    && dir is string d && d.Length > 0)
                    return System.IO.Path.Combine(d, "Settings", "CurrentSettings.vssettings");
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.CurrentSettingsPath", ex);
            }

            return null;
        }

        /// <summary>Background thread only (disk).</summary>
        private static List<KeyValuePair<string, string>> ReadUserShortcuts(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return new List<KeyValuePair<string, string>>();
                return Chords.UserShortcuts(System.IO.File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                Log.Error("IntelisCommands.ReadUserShortcuts", ex);
                return new List<KeyValuePair<string, string>>();
            }
        }

        private static string SafeName(EnvDTE.Command cmd)
        {
            try { return string.IsNullOrEmpty(cmd.Name) ? cmd.Guid + ":" + cmd.ID : cmd.Name; }
            catch { return "?"; }
        }
    }
}
