using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Copilot
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "e25b8a49-6f7d-4c2e-9b94-3a8f2d0c6e75";
        public static readonly Guid CommandSet = new Guid("3f8a6c21-9d47-4e5b-b1c8-7a2e5d9f0c63");

        private const int CmdPopupToggle = 0x0100;
        private const int CmdCommitTab = 0x0101;
        private const int CmdCommitEnter = 0x0102;
        private const int CmdCommitBoth = 0x0103;
        private const int CmdKeyRoute = 0x0104;
        private const int CmdDismissNow = 0x0105;
        private const int CmdProbeChain = 0x0106;
        private const int CmdDumpState = 0x0107;

        private IVsStatusbar _statusBar;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                // Background thread: all disk I/O here.
                LoadMarker.Write("Spike.Copilot", typeof(SpikePackage).Assembly);
                SpikeState.InstallationVersionRaw = SpikeState.ReadInstallationVersion();
                SpikeLog.Write("package-init",
                    "asm=" + typeof(SpikePackage).Assembly.GetName().Version +
                    "\tinstallationVersion=" + SpikeState.InstallationVersionRaw +
                    "\tprocessArch=" + RuntimeInformation.ProcessArchitecture +
                    "\tpredicate=" + ViewPredicate.Name + "\t" + SpikeState.Describe() +
                    "\tswFreq=" + SpikeState.SwFrequency + "\tlog=" + SpikeLog.FilePath);
                GhostTracker.InitAssemblyWatch();
                ActivityLog.TryLogInformation("Spike.Copilot", "loaded 0.0.1.0");
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(bg)", ex);
            }

            try
            {
                var mcs = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
                object status = await GetServiceAsync(typeof(SVsStatusbar));

                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                SpikeLog.SetUiThread(Environment.CurrentManagedThreadId);
                _statusBar = status as IVsStatusbar;
                GhostTracker.InitContexts();

                if (mcs != null)
                {
                    Add(mcs, CmdPopupToggle, OnPopupToggle, c => { c.Checked = SpikeState.PopupOpen; });
                    Add(mcs, CmdCommitTab, (s, e) => SetCommit(CommitKey.Tab), c => { c.Checked = SpikeState.CommitKey == CommitKey.Tab; });
                    Add(mcs, CmdCommitEnter, (s, e) => SetCommit(CommitKey.Enter), c => { c.Checked = SpikeState.CommitKey == CommitKey.Enter; });
                    Add(mcs, CmdCommitBoth, (s, e) => SetCommit(CommitKey.Both), c => { c.Checked = SpikeState.CommitKey == CommitKey.Both; });
                    Add(mcs, CmdKeyRoute, OnKeyRoute, c => { c.Checked = SpikeState.KeyRouteDiagnostics; });
                    Add(mcs, CmdDismissNow, OnDismissNow, null);
                    Add(mcs, CmdProbeChain, OnProbeChain, null);
                    Add(mcs, CmdDumpState, OnDumpState, null);
                    SpikeLog.Write("menu-registered", "commands=8");
                }
                else
                {
                    SpikeLog.Write("menu-unavailable", "");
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

        private void OnPopupToggle(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeState.PopupOpen = !SpikeState.PopupOpen;
            SpikeLog.Write("flag-changed", "reason=menu-popup-toggle\t" + SpikeState.Describe() + "\tviews=" + ViewRegistry.Count);
            ShowStatus();
        }

        private void SetCommit(CommitKey key)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeState.CommitKey = key;
            SpikeLog.Write("flag-changed", "reason=menu-commit-" + key + "\t" + SpikeState.Describe());
            ShowStatus();
        }

        private void OnKeyRoute(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeState.KeyRouteDiagnostics = !SpikeState.KeyRouteDiagnostics;
            SpikeLog.Write("flag-changed", "reason=menu-keyroute\t" + SpikeState.Describe());
            ShowStatus();
        }

        private void OnDismissNow(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            // Clicking the menu moves focus away from the editor; use the most recently focused tracked view.
            var st = ViewRegistry.Focused ?? LastFocused();
            SpikeLog.Write("dismiss-menu", "view=" + (st?.Id ?? 0) + "\tghostEvt=" + (st?.GhostVisible ?? -1));
            if (st != null) GhostTracker.Dismiss(st, "menu");
        }

        private static ViewState LastFocused()
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            ViewState best = null;
            foreach (var st in ViewRegistry.All)
            {
                if (best == null || st.LastKeyTicks > best.LastKeyTicks || st.LastDisplayedTicks > best.LastDisplayedTicks) best = st;
            }
            return best;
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
            sb.Append(SpikeState.Describe()).Append("\tinstallationVersion=").Append(SpikeState.InstallationVersionRaw)
              .Append('\t').Append(GhostTracker.DumpService()).Append("\tviews=").Append(ViewRegistry.Count);
            foreach (var st in ViewRegistry.All)
            {
                int api = GhostTracker.QueryDisplayed(st.WpfView, out long ticks);
                sb.Append("\tview").Append(st.Id).Append("=by:").Append(st.AttachedBy)
                  .Append(",ghostEvt:").Append(st.GhostVisible).Append(",ghostApi:").Append(api).Append(",apiTicks:").Append(ticks)
                  .Append(",kind:").Append((GhostKind)st.GhostKind).Append(",provider:").Append(st.GhostProvider)
                  .Append(",optGrayText:").Append(st.OptGrayText)
                  .Append(",displayed:").Append(st.DisplayCount).Append(",accepted:").Append(st.AcceptCount)
                  .Append(",dismissed:").Append(st.DismissCount).Append(",rejected:").Append(st.RejectCount)
                  .Append(",ourCommits:").Append(st.OurCommitCount)
                  .Append(",reattach:").Append(st.ReattachCount).Append(",probe:").Append(st.LastProbe)
                  .Append(",next:").Append(ChainProbe.Describe(st.Filter?.Next));
            }
            SpikeLog.Write("dump-state", sb.ToString());
        }

        private void ShowStatus()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                _statusBar?.SetText("Spike.Copilot: popup " + (SpikeState.PopupOpen ? "OPEN" : "closed") +
                                    ", commit " + SpikeState.CommitKey + (SpikeState.KeyRouteDiagnostics ? "" : " (key-route off)"));
            }
            catch (Exception ex)
            {
                Guard.Report("ShowStatus", ex);
            }
        }
    }
}
