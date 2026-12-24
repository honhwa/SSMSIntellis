using System;
using System.ComponentModel.Design;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.AsyncCompletion
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    [ProvideMenuResource("Menus.ctmenu", 1)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "f36c9b5a-7a8e-4d3f-8ca5-4b9a3e1d7f86";
        public static readonly Guid CommandSet = new Guid("8d41c7e2-5b93-4a6f-9e20-3f7a1c5d8b64");

        private const int CmdFilter = 0x0100;
        private const int CmdSource = 0x0101;
        private const int CmdCtrlSpace = 0x0102;
        private const int CmdPassKey = 0x0103;
        private const int CmdDumpState = 0x0104;

        private IVsStatusbar _statusBar;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                // Background thread: disk I/O and the one-time 5,000 item build (pre-warm) happen here.
                LoadMarker.Write("Spike.AsyncCompletion", typeof(SpikePackage).Assembly);
                SpikeLog.Write("package-init",
                    "asm=" + typeof(SpikePackage).Assembly.GetName().Version +
                    "\tinstallationVersion=" + SpikeState.ReadInstallationVersion() +
                    "\tprocessArch=" + RuntimeInformation.ProcessArchitecture +
                    "\tpredicate=" + SqlBufferPredicate.Name + "\t" + SpikeState.Describe() +
                    "\tswFreq=" + SpikeState.SwFrequency + "\tlog=" + SpikeLog.FilePath);
                StaticItems.GetContext(SpikeCompletionSource.Instance);
                ActivityLog.TryLogInformation("Spike.AsyncCompletion", "loaded 0.0.1.0");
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

                if (mcs != null)
                {
                    Add(mcs, CmdFilter, OnFilterToggle, c => c.Checked = SpikeState.FilterAttached);
                    Add(mcs, CmdSource, (s, e) => Toggle("source", () => SpikeState.SourceActive = !SpikeState.SourceActive), c => c.Checked = SpikeState.SourceActive);
                    Add(mcs, CmdCtrlSpace, (s, e) => Toggle("ctrl-space", () => SpikeState.CtrlSpaceTrigger = !SpikeState.CtrlSpaceTrigger), c => c.Checked = SpikeState.CtrlSpaceTrigger);
                    Add(mcs, CmdPassKey, (s, e) => Toggle("disallowed-key", () => SpikeState.DisallowedPassKey = !SpikeState.DisallowedPassKey), c => c.Checked = SpikeState.DisallowedPassKey);
                    Add(mcs, CmdDumpState, OnDumpState, null);
                    SpikeLog.Write("menu-registered", "commands=5");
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

        private void OnFilterToggle(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeState.FilterAttached = !SpikeState.FilterAttached;
            foreach (var st in ViewRegistry.Snapshot())
            {
                if (SpikeState.FilterAttached) ViewRegistry.AttachFilter(st, "menu");
                else ViewRegistry.DetachFilter(st, "menu");
            }

            LogMode("filter");
        }

        private void Toggle(string what, Action flip)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            flip();
            LogMode(what);
        }

        private void LogMode(string what)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            SpikeLog.Write("mode-changed", "what=" + what + "\t" + SpikeState.Describe() + "\tviews=" + ViewRegistry.Count +
                "\tsw=" + System.Diagnostics.Stopwatch.GetTimestamp());
            ShowStatus();
        }

        private void OnDumpState(object sender, EventArgs e)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            var sb = new StringBuilder();
            sb.Append(SpikeState.Describe()).Append("\tviews=").Append(ViewRegistry.Count).Append("\titemsBuildTicks=").Append(StaticItems.BuildTicks);
            foreach (var st in ViewRegistry.Snapshot())
            {
                sb.Append("\tview").Append(st.Id).Append("=filter:").Append(st.Filter != null ? "1" : "0")
                  .Append(",ct:").Append(st.WpfView?.TextBuffer.ContentType.TypeName)
                  .Append(",asyncOpen:").Append(SpikeState.B(ViewRegistry.AsyncSessionOpen(st.WpfView)))
                  .Append(",legacyActive:").Append(SpikeState.B(ViewRegistry.LegacyActive(st.WpfView)));
            }

            SpikeLog.Write("dump-state", sb.ToString());
        }

        private void ShowStatus()
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                _statusBar?.SetText("Spike.AsyncCompletion: filter=" + (SpikeState.FilterAttached ? "on" : "off") +
                    " source=" + (SpikeState.SourceActive ? "on" : "off") + " ctrlSpace=" + (SpikeState.CtrlSpaceTrigger ? "trigger" : "forward") +
                    " disallowedKey=" + (SpikeState.DisallowedPassKey ? "pass" : "cancel"));
            }
            catch (Exception ex)
            {
                Guard.Report("ShowStatus", ex);
            }
        }
    }
}
