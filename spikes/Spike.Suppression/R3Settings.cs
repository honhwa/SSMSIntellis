using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Threading;
using Microsoft.VisualStudio.Utilities.UnifiedSettings;
using Task = System.Threading.Tasks.Task;

namespace Spike.Suppression
{
    /// <summary>
    /// Service id only. The real type Microsoft.Internal.VisualStudio.Shell.Interop.SVsUnifiedSettingsManager lives in
    /// Microsoft.Internal.VisualStudio.Interop (PrivateAssemblies, not in the public SDK). GetServiceAsync uses Type.GUID,
    /// so a local type with the same GUID (read from the 22.9 install with ildasm) resolves the same service.
    /// </summary>
    [System.Runtime.InteropServices.Guid("e3684f31-344e-42ea-9047-b620fdc7ac25")]
    internal interface SVsUnifiedSettingsManagerId
    {
    }

    /// <summary>
    /// R3: per-language "Auto list members" preference for T-SQL, behind a version switch, with snapshot and guaranteed restore.
    /// Only used when enableR3=true in the spike config AND the owner selects "Rung R3" from the menu.
    ///
    /// Setting location (read-only inspection of the 22.9 install, 2026-09-14):
    ///  - 22.6+ (Unified Settings): template "languages.defaults.general.showCompletionOnTyping.autoListMembers" in
    ///    Common7\IDE\CommonExtensions\Microsoft\Editor\UnifiedSettings\registration.json, copied per language service with
    ///    $lang$ replaced by the language moniker; migration "pass" from SettingsManager "TextEditor.$lang$.Auto List Members".
    ///    The SQL LS moniker "sql" is inferred from RadLangSvc.registration.json ("languages.sql.intelliSense.*").
    ///  - 22.3-22.5 (classic): LANGPREFERENCES2.fAutoListMembers for LS {c4d96929-...} via IVsTextManager2 (UNVERIFIED on 22.3).
    ///  - Never touched: languages.sql.intelliSense.enableIntellisense / underlineErrors (P-24).
    /// </summary>
    internal static class R3Settings
    {
        public const string UnifiedKey = "languages.sql.general.showCompletionOnTyping.autoListMembers";

        /// <summary>Read-only probes to confirm the per-language moniker at runtime.</summary>
        private static readonly string[] ProbeKeys =
        {
            UnifiedKey,
            "languages.SQL.general.showCompletionOnTyping.autoListMembers",
            "languages.tsql.general.showCompletionOnTyping.autoListMembers",
            "languages.transact-sql.general.showCompletionOnTyping.autoListMembers",
            "languages.defaults.general.showCompletionOnTyping.autoListMembers",
        };

        private static readonly Version UnifiedFrom = new Version(22, 6);
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);

        public static string SnapshotPath { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SsmsIntelis", "spikes", "Spike.Suppression.r3-snapshot.txt");

        private static ISettingsManager _usm;
        private static IVsTextManager2 _tm;
        private static Snapshot _snapshot; // non-null while our value is applied

        private sealed class Snapshot
        {
            public R3Branch Branch;
            public string Key;
            public bool Value;
            public string Persisted; // unified: "1"/"0"/"?"; classic: "n/a"
        }

        public static bool IsApplied => _snapshot != null;

        /// <summary>Background thread. Gets services, logs a read-only baseline and recovers a leftover snapshot.</summary>
        public static async Task InitAsync(AsyncPackage package)
        {
            try
            {
                _usm = await package.GetServiceAsync(typeof(SVsUnifiedSettingsManagerId)) as ISettingsManager;
                _tm = await package.GetServiceAsync(typeof(SVsTextManager)) as IVsTextManager2;
                await LogReadbackAsync("init");

                // LogReadbackAsync ends on the UI thread; file I/O must not.
                await System.Threading.Tasks.TaskScheduler.Default;
                if (File.Exists(SnapshotPath))
                {
                    var snap = ParseSnapshot(File.ReadAllText(SnapshotPath));
                    SpikeLog.Write("r3-recovery-found", "file=" + SnapshotPath + "\t" + Describe(snap));
                    if (snap != null)
                    {
                        _snapshot = snap;
                        await RestoreAsync("recovery-at-startup", skipIfEqual: true);
                    }
                }
            }
            catch (Exception ex)
            {
                Guard.Report("R3.InitAsync", ex);
            }
        }

        public static R3Branch ResolveBranch(out string why)
        {
            if (SpikeState.R3BranchOverride != R3Branch.Auto)
            {
                why = "config-override";
                return SpikeState.R3BranchOverride;
            }

            var v = SpikeState.InstallationVersion;
            if (v == null)
            {
                why = "installationVersion-unknown";
                return R3Branch.Auto; // refuse
            }

            why = "installationVersion=" + v;
            return v >= UnifiedFrom ? R3Branch.Unified : R3Branch.Classic;
        }

        public static async Task ApplyAsync(string reason)
        {
            await Gate.WaitAsync();
            try
            {
                if (_snapshot != null)
                {
                    SpikeLog.Write("r3-apply-skip", "reason=" + reason + "\talready-applied\t" + Describe(_snapshot));
                    return;
                }

                var branch = ResolveBranch(out string why);
                if (branch == R3Branch.Auto)
                {
                    SpikeLog.Write("r3-apply-refused", "reason=" + reason + "\t" + why);
                    return;
                }

                // 1. Snapshot the current value.
                var snap = new Snapshot { Branch = branch };
                if (branch == R3Branch.Classic)
                {
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    if (!TryReadClassic(out bool cur, out string info))
                    {
                        SpikeLog.Write("r3-apply-refused", "reason=" + reason + "\tclassic-read-failed\t" + info);
                        return;
                    }
                    snap.Key = "LANGPREFERENCES2.fAutoListMembers{" + ViewPredicate.SqlLanguageServiceGuid + "}";
                    snap.Value = cur;
                    snap.Persisted = "n/a";
                }
                else
                {
                    await System.Threading.Tasks.TaskScheduler.Default;
                    if (!TryReadUnified(UnifiedKey, out bool cur, out string outcome, out string persisted))
                    {
                        SpikeLog.Write("r3-apply-refused", "reason=" + reason + "\tunified-read-failed\t" + outcome);
                        return;
                    }
                    snap.Key = UnifiedKey;
                    snap.Value = cur;
                    snap.Persisted = persisted;
                }

                // 2. Persist the snapshot before changing anything (crash recovery). Background thread.
                await System.Threading.Tasks.TaskScheduler.Default;
                Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath));
                File.WriteAllText(SnapshotPath, FormatSnapshot(snap), new UTF8Encoding(false));
                _snapshot = snap;
                SpikeLog.Write("r3-snapshot", "reason=" + reason + "\t" + why + "\t" + Describe(snap) + "\tfile=" + SnapshotPath);

                // 3. Apply "off" and read back.
                string writeInfo = await WriteAsync(branch, snap.Key, false);
                string readBack = await ReadBackAsync(branch, snap.Key);
                SpikeLog.Write("r3-apply", "reason=" + reason + "\tbranch=" + branch + "\tkey=" + snap.Key + "\texpected=0\t" + readBack + "\twrite=" + writeInfo);
            }
            catch (Exception ex)
            {
                Guard.Report("R3.ApplyAsync", ex);
            }
            finally
            {
                Gate.Release();
            }
        }

        public static async Task RestoreAsync(string reason, bool skipIfEqual = false)
        {
            await Gate.WaitAsync();
            try
            {
                var snap = _snapshot;
                if (snap == null)
                {
                    SpikeLog.Write("r3-restore-skip", "reason=" + reason + "\tnothing-applied");
                    return;
                }

                var before = await ReadStateAsync(snap);
                string writeInfo = "skipped-equal";
                // Recovery: when the effective value already matches, don't write at all (a write would only pin the value).
                if (!(skipIfEqual && before.ReadOk && before.Value == snap.Value))
                {
                    writeInfo = await WriteAsync(snap.Branch, snap.Key, snap.Value);
                }

                var after = await ReadStateAsync(snap);
                string verdict = Verdict(snap, after, out bool valueOk);
                SpikeLog.Write("r3-restore",
                    "reason=" + reason + "\tbranch=" + snap.Branch + "\tkey=" + snap.Key + "\texpected=" + (snap.Value ? "1" : "0") +
                    "\toriginalPersisted=" + snap.Persisted + "\tbefore=" + before + "\tafter=" + after + "\twrite=" + writeInfo +
                    "\t" + verdict);

                // Delete the snapshot once the effective value is back. A persisted-state mismatch cannot be repaired by
                // retrying (no reset API), so keeping the file would only repeat the same failed restore at every start.
                if (valueOk)
                {
                    _snapshot = null;
                    await System.Threading.Tasks.TaskScheduler.Default;
                    if (File.Exists(SnapshotPath)) File.Delete(SnapshotPath);
                    SpikeLog.Write("r3-snapshot-deleted", "file=" + SnapshotPath);
                }
            }
            catch (Exception ex)
            {
                Guard.Report("R3.RestoreAsync", ex);
            }
            finally
            {
                Gate.Release();
            }
        }

        /// <summary>
        /// Shutdown backstop (UI thread, synchronous, no file I/O). The snapshot file stays; if this fails the next
        /// startup restores via InitAsync. Owner steps always restore via the menu before exit.
        /// </summary>
        public static void RestoreAtShutdown()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                var snap = _snapshot;
                if (snap == null) return;
                bool classic = snap.Branch == R3Branch.Classic;
                var before = classic ? ReadStateClassic() : ReadStateUnified(snap.Key);
                string info = classic ? WriteClassic(snap.Value) : WriteUnified(snap.Key, snap.Value);
                var after = classic ? ReadStateClassic() : ReadStateUnified(snap.Key);
                string verdict = Verdict(snap, after, out _);
                SpikeLog.Write("r3-restore",
                    "reason=shutdown\tbranch=" + snap.Branch + "\tkey=" + snap.Key + "\texpected=" + (snap.Value ? "1" : "0") +
                    "\toriginalPersisted=" + snap.Persisted + "\tbefore=" + before + "\tafter=" + after + "\twrite=" + info +
                    "\t" + verdict + "\tnote=snapshot-file-kept-until-next-start");
            }
            catch (Exception ex)
            {
                Guard.Report("R3.RestoreAtShutdown", ex);
            }
        }

        /// <summary>Read-only S5 evidence: current classic and unified values. Safe in every mode.</summary>
        public static async Task LogReadbackAsync(string phase)
        {
            try
            {
                var sb = new StringBuilder("phase=" + phase);
                await System.Threading.Tasks.TaskScheduler.Default;
                foreach (var key in ProbeKeys)
                {
                    TryReadUnified(key, out bool v, out string outcome, out string persisted);
                    sb.Append("\t").Append(key).Append("=").Append(outcome == "Success" ? (v ? "1" : "0") : outcome).Append("(persisted=").Append(persisted).Append(")");
                }

                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                bool okClassic = TryReadClassic(out bool classic, out string info);
                sb.Append("\tclassic.fAutoListMembers=").Append(okClassic ? (classic ? "1" : "0") : info);
                sb.Append("\tsnapshotApplied=").Append(_snapshot != null ? "1" : "0");
                SpikeLog.Write("settings-readback", sb.ToString());
            }
            catch (Exception ex)
            {
                Guard.Report("R3.LogReadbackAsync", ex);
            }
        }

        /// <summary>Synchronous variant for shutdown (UI thread).</summary>
        public static void LogReadbackSync(string phase)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                TryReadUnified(UnifiedKey, out bool v, out string outcome, out string persisted);
                bool okClassic = TryReadClassic(out bool classic, out string info);
                SpikeLog.Write("settings-readback",
                    "phase=" + phase + "\t" + UnifiedKey + "=" + (outcome == "Success" ? (v ? "1" : "0") : outcome) + "(persisted=" + persisted + ")" +
                    "\tclassic.fAutoListMembers=" + (okClassic ? (classic ? "1" : "0") : info) + "\tsnapshotApplied=" + (_snapshot != null ? "1" : "0"));
            }
            catch (Exception ex)
            {
                Guard.Report("R3.LogReadbackSync", ex);
            }
        }

        private static async System.Threading.Tasks.Task<string> WriteAsync(R3Branch branch, string key, bool value)
        {
            if (branch == R3Branch.Classic)
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                return WriteClassic(value);
            }

            await System.Threading.Tasks.TaskScheduler.Default;
            return WriteUnified(key, value);
        }

        private sealed class State
        {
            public bool ReadOk;
            public bool Value;
            public string Persisted; // unified: "1" / "0" / outcome name; classic: "unobservable"
            public string Info;

            public override string ToString()
                => ReadOk ? "value:" + (Value ? "1" : "0") + ",persisted:" + Persisted : "read-failed:" + Info;
        }

        /// <summary>Classic: UI thread. Unified: any thread.</summary>
        private static State ReadStateClassic()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var s = new State { Persisted = "unobservable" }; // IVsTextManager2 cannot tell an explicit value from the default
            s.ReadOk = TryReadClassic(out s.Value, out s.Info);
            return s;
        }

        private static State ReadStateUnified(string key)
        {
            var s = new State();
            s.ReadOk = TryReadUnified(key, out s.Value, out s.Info, out s.Persisted);
            return s;
        }

        private static async System.Threading.Tasks.Task<State> ReadStateAsync(Snapshot snap)
        {
            if (snap.Branch == R3Branch.Classic)
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                return ReadStateClassic();
            }

            await System.Threading.Tasks.TaskScheduler.Default;
            return ReadStateUnified(snap.Key);
        }

        /// <summary>
        /// RESTORE_OK requires the effective value AND the persisted state to match the snapshot.
        /// ISettingsWriter (Microsoft.VisualStudio.Utilities 17.14, checked via metadata) has only EnqueueChange,
        /// EnqueueArrayChange, RequestCommit and Commit; SettingWriteOptions is None|ApplyMigration; a null value throws.
        /// There is no reset/remove, so "was default, now explicitly persisted" cannot be undone and is reported, not hidden.
        /// </summary>
        private static string Verdict(Snapshot snap, State now, out bool valueOk)
        {
            valueOk = now.ReadOk && now.Value == snap.Value;
            if (!valueOk) return "RESTORE_OK=0\treason=value-mismatch";

            if (snap.Branch == R3Branch.Classic)
                return "RESTORE_OK=UNVERIFIED\treason=persisted-state-unobservable-classic";

            if (string.Equals(snap.Persisted, now.Persisted, StringComparison.Ordinal))
                return "RESTORE_OK=1";

            if (string.Equals(snap.Persisted, "0", StringComparison.Ordinal) && string.Equals(now.Persisted, "1", StringComparison.Ordinal))
                return "RESTORE_OK=0\treason=persisted-state-not-restorable";

            return "RESTORE_OK=0\treason=persisted-state-mismatch(snapshot=" + snap.Persisted + ",now=" + now.Persisted + ")";
        }

        private static async System.Threading.Tasks.Task<string> ReadBackAsync(R3Branch branch, string key)
        {
            if (branch == R3Branch.Classic)
            {
                await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                return TryReadClassic(out bool c, out string info) ? "actual=" + (c ? "1" : "0") : "read-failed=" + info;
            }

            await System.Threading.Tasks.TaskScheduler.Default;
            return TryReadUnified(key, out bool u, out string outcome, out string persisted)
                ? "persisted=" + persisted + "\tactual=" + (u ? "1" : "0")
                : "read-failed=" + outcome;
        }

        private static bool TryReadClassic(out bool value, out string info)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            value = false;
            if (_tm == null) { info = "<no IVsTextManager2>"; return false; }
            var lp = new LANGPREFERENCES2[1];
            lp[0].guidLang = ViewPredicate.SqlLanguageServiceGuid;
            int hr = _tm.GetUserPreferences2(null, null, lp, null);
            info = "hr=0x" + hr.ToString("X8");
            if (hr != VSConstants.S_OK) return false;
            value = lp[0].fAutoListMembers != 0;
            return true;
        }

        private static string WriteClassic(bool value)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (_tm == null) return "<no IVsTextManager2>";
            var lp = new LANGPREFERENCES2[1];
            lp[0].guidLang = ViewPredicate.SqlLanguageServiceGuid;
            int hr = _tm.GetUserPreferences2(null, null, lp, null);
            if (hr != VSConstants.S_OK) return "get-hr=0x" + hr.ToString("X8");
            lp[0].fAutoListMembers = value ? 1u : 0u;
            hr = _tm.SetUserPreferences2(null, null, lp, null);
            return "classic-set-hr=0x" + hr.ToString("X8");
        }

        private static bool TryReadUnified(string key, out bool value, out string outcome, out string persisted)
        {
            value = false;
            persisted = "?";
            if (_usm == null) { outcome = "<no ISettingsManager>"; return false; }
            try
            {
                var reader = _usm.GetReader();
                var r = reader.GetValue<bool>(key, SettingReadOptions.NoRequirements);
                outcome = r.Outcome.ToString();
                var p = reader.GetValue<bool>(key, SettingReadOptions.NoFallbackToDefault);
                persisted = p.Outcome == SettingRetrievalOutcome.Success ? "1" : (p.Outcome == SettingRetrievalOutcome.NotPersisted ? "0" : p.Outcome.ToString());
                if (r.Outcome != SettingRetrievalOutcome.Success) return false;
                value = r.Value;
                return true;
            }
            catch (Exception ex)
            {
                outcome = "<err " + ex.GetType().Name + ">";
                return false;
            }
        }

        private static string WriteUnified(string key, bool value)
        {
            if (_usm == null) return "<no ISettingsManager>";
            try
            {
                var writer = _usm.GetWriter("SsmsIntelis.Spike.Suppression");
                var change = writer.EnqueueChange(key, value);
                var commit = writer.RequestCommit("SSMS Intelis spike R3 (temporary, restored)");
                return "enqueue=" + change.Outcome + "\tcommit=" + commit.Outcome + "\tcommitMsg=" + commit.Message;
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ": " + ex.Message + ">";
            }
        }

        private static string FormatSnapshot(Snapshot s)
        {
            return "branch=" + s.Branch + "\r\nkey=" + s.Key + "\r\nvalue=" + (s.Value ? "1" : "0") +
                   "\r\npersisted=" + s.Persisted + "\r\nutc=" + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\r\n";
        }

        private static Snapshot ParseSnapshot(string text)
        {
            var s = new Snapshot();
            bool hasBranch = false, hasKey = false, hasValue = false;
            foreach (var raw in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int eq = raw.IndexOf('=');
                if (eq <= 0) continue;
                string k = raw.Substring(0, eq), v = raw.Substring(eq + 1);
                if (string.Equals(k, "branch", StringComparison.Ordinal)) hasBranch = Enum.TryParse(v, false, out s.Branch) && s.Branch != R3Branch.Auto;
                else if (string.Equals(k, "key", StringComparison.Ordinal)) { s.Key = v; hasKey = v.Length > 0; }
                else if (string.Equals(k, "value", StringComparison.Ordinal)) { s.Value = string.Equals(v, "1", StringComparison.Ordinal); hasValue = true; }
                else if (string.Equals(k, "persisted", StringComparison.Ordinal)) s.Persisted = v;
            }
            return hasBranch && hasKey && hasValue ? s : null;
        }

        private static string Describe(Snapshot s)
        {
            return s == null ? "snapshot=<invalid>" : "branch=" + s.Branch + "\tkey=" + s.Key + "\tvalue=" + (s.Value ? "1" : "0") + "\tpersisted=" + s.Persisted;
        }
    }
}
