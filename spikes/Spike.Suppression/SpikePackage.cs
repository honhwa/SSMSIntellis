using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using EnvDTE;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Suppression
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "b72e5d18-3c4a-4f9b-8e61-0d5c9a7f3b42";
        public static readonly Guid CommandSet = new Guid("5c0e9a31-7d24-4b8f-a6e3-91d2c4b7f058");

        private const int CmdPassthrough = 0x0100;
        private const int CmdR1 = 0x0101;
        private const int CmdR2 = 0x0102;
        private const int CmdR3 = 0x0103;
        private const int CmdDiagnostics = 0x0104;
        private const int CmdProbeChain = 0x0105;
        private const int CmdDumpState = 0x0106;

        private IVsStatusbar _statusBar;
        private DTEEvents _dteEvents; // keep a reference, or the COM event sink is collected

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                // Background thread: all disk I/O here.
                LoadMarker.Write("Spike.Suppression", typeof(SpikePackage).Assembly);
                string cfg = SpikeConfig.Load();
                string ver = SpikeConfig.ReadInstallationVersion();
                SpikeState.InstallationVersionRaw = ver;
                SpikeLog.Write("package-init",
                    "asm=" + typeof(SpikePackage).Assembly.GetName().Version +
                    "\tinstallationVersion=" + ver +
                    "\tprocessArch=" + RuntimeInformation.ProcessArchitecture +
                    "\tconfig=" + cfg + "\tenableR3=" + SpikeState.EnableR3 + "\tautoReattach=" + SpikeState.AutoReattach +
                    "\tdiagnostics=" + SpikeState.Diagnostics + "\tr3Branch=" + SpikeState.R3BranchOverride +
                    "\tr3BranchResolved=" + R3Settings.ResolveBranch(out string why) + "(" + why + ")" +
                    "\tpredicate=" + ViewPredicate.Name + "\tmode=" + SpikeState.EffectiveName +
                    "\tswFreq=" + SpikeState.SwFrequency + "\tlog=" + SpikeLog.FilePath);
                ActivityLog.TryLogInformation("Spike.Suppression", "loaded 0.0.1.0");
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(bg)", ex);
            }

            try
            {
                await R3Settings.InitAsync(this);

                var mcs = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
                object status = await GetServiceAsync(typeof(SVsStatusbar));
                object dteService = await GetServiceAsync(typeof(DTE));

                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                SpikeLog.SetUiThread(Environment.CurrentManagedThreadId);
                _statusBar = status as IVsStatusbar;
                var dteObj = dteService as DTE;

                if (mcs != null)
                {
                    Add(mcs, CmdPassthrough, OnPassthrough, c => { c.Checked = SpikeState.Passthrough; });
                    Add(mcs, CmdR1, (s, e) => SelectRung(Rung.R1), c => { c.Checked = SpikeState.Rung == Rung.R1; });
                    Add(mcs, CmdR2, (s, e) => SelectRung(Rung.R2), c => { c.Checked = SpikeState.Rung == Rung.R2; });
                    Add(mcs, CmdR3, (s, e) => SelectRung(Rung.R3), c => { c.Checked = SpikeState.Rung == Rung.R3; c.Enabled = SpikeState.EnableR3; });
                    Add(mcs, CmdDiagnostics, OnDiagnostics, c => { c.Checked = SpikeState.Diagnostics; });
                    Add(mcs, CmdProbeChain, OnProbeChain, null);
                    Add(mcs, CmdDumpState, OnDumpState, null);
                    SpikeLog.Write("menu-registered", "commands=7");
                }
                else
                {
                    SpikeLog.Write("menu-unavailable", "");
                }

                if (dteObj != null)
                {
                    _dteEvents = dteObj.Events.DTEEvents;
                    _dteEvents.OnBeginShutdown += OnBeginShutdown;
                }

                ShowStatus();
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(ui)", ex);
            }
        }

        private static void Add(OleMenuCommandService mcs, int id, EventHandler invoke, Action<OleMenuCommand> query)
        {
            var cmd = new OleMenuCommand((s, e) =>
            {
                try { invoke(s, e); } catch (Exception ex) { Guard.Report("MenuCommand 0x" + id.ToString("X4"), ex); }
            }, new CommandID(CommandSet, id));
            if (query != null)
            {
                cmd.BeforeQueryStatus += (s, e) =>
                {
                    try { query((OleMenuCommand)s); } catch (Exception ex) { Guard.Report("BeforeQueryStatus 0x" + id.ToString("X4"), ex); }
                };
            }
            mcs.AddCommand(cmd);
        }

        private void OnPassthrough(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            int before = SpikeState.Effective;
            SpikeState.Passthrough = !SpikeState.Passthrough;
            ModeChanged(before, "menu-passthrough-toggle");
        }

        private void SelectRung(Rung rung)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (rung == Rung.R3 && !SpikeState.EnableR3)
            {
                SpikeLog.Write("mode-refused", "R3 requires enableR3=true in " + SpikeConfig.FilePath);
                return;
            }

            int before = SpikeState.Effective;
            SpikeState.Rung = rung;
            SpikeState.Passthrough = false;
            ModeChanged(before, "menu-select-" + rung);
        }

        private void ModeChanged(int before, string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            int after = SpikeState.Effective;
            SpikeLog.Write("mode-changed",
                "reason=" + reason + "\tfrom=" + Name(before) + "\tto=" + Name(after) + "\tviews=" + ViewRegistry.Count +
                "\tsw=" + System.Diagnostics.Stopwatch.GetTimestamp());

            // Dismiss anything native that is open right now so the new mode starts clean (not on toggle to passthrough).
            if (after != 0)
            {
                foreach (var st in ViewRegistry.All)
                    NativeCompletion.DismissAll(st.VsView, st.WpfView);
            }

#pragma warning disable VSSDK007 // fire-and-forget by design; the called methods catch and log everything
            if (before == (int)Rung.R3 && after != (int)Rung.R3)
                _ = JoinableTaskFactory.RunAsync(() => R3Settings.RestoreAsync(reason));
            else if (after == (int)Rung.R3 && before != (int)Rung.R3)
                _ = JoinableTaskFactory.RunAsync(() => R3Settings.ApplyAsync(reason));
#pragma warning restore VSSDK007

            ShowStatus();
        }

        private void OnDiagnostics(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeState.Diagnostics = !SpikeState.Diagnostics;
            SpikeLog.Write("diagnostics-changed", "diagnostics=" + SpikeState.Diagnostics);
            ShowStatus();
        }

        private void OnProbeChain(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeLog.Write("probe-chain-menu", "views=" + ViewRegistry.Count);
            foreach (var st in ViewRegistry.All) ChainProbe.ProbeNow(st, "menu");
        }

        private void OnDumpState(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var sb = new StringBuilder();
            sb.Append("mode=").Append(SpikeState.EffectiveName).Append("\trung=").Append(SpikeState.Rung)
              .Append("\tdiagnostics=").Append(SpikeState.Diagnostics).Append("\tenableR3=").Append(SpikeState.EnableR3)
              .Append("\tr3Applied=").Append(R3Settings.IsApplied).Append("\tinstallationVersion=").Append(SpikeState.InstallationVersionRaw)
              .Append("\tviews=").Append(ViewRegistry.Count);
            foreach (var st in ViewRegistry.All)
            {
                sb.Append("\tview").Append(st.Id).Append("=by:").Append(st.AttachedBy).Append(",reattach:").Append(st.ReattachCount)
                  .Append(",probe:").Append(st.LastProbe).Append(",next:").Append(ChainProbe.Describe(st.Filter?.Next));
            }
            SpikeLog.Write("dump-state", sb.ToString());
#pragma warning disable VSSDK007
            _ = JoinableTaskFactory.RunAsync(() => R3Settings.LogReadbackAsync("menu-dump"));
#pragma warning restore VSSDK007
        }

        private void OnBeginShutdown()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                SpikeLog.Write("shutdown", "mode=" + SpikeState.EffectiveName + "\tr3Applied=" + R3Settings.IsApplied);
                R3Settings.RestoreAtShutdown();
                R3Settings.LogReadbackSync("shutdown");
            }
            catch (Exception ex)
            {
                Guard.Report("OnBeginShutdown", ex);
            }
        }

        private void ShowStatus()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                _statusBar?.SetText("Spike.Suppression: " + SpikeState.EffectiveName + (SpikeState.Diagnostics ? "" : " (diagnostics off)"));
            }
            catch (Exception ex)
            {
                Guard.Report("ShowStatus", ex);
            }
        }

        private static string Name(int mode) => mode == 0 ? "Passthrough" : ((Rung)mode).ToString();
    }
}
