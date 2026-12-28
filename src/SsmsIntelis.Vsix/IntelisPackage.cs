using System;
using System.ComponentModel.Design;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using SsmsIntelis.Vsix.Commands;
using SsmsIntelis.Vsix.Completion;
using SsmsIntelis.Vsix.Connection;
using SsmsIntelis.Vsix.Infrastructure;
using SsmsIntelis.Vsix.Options;
using Task = System.Threading.Tasks.Task;

// VSTHRD010: COM calls run after SwitchToMainThreadAsync.
#pragma warning disable VSTHRD010

namespace SsmsIntelis.Vsix
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(IntelisPackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    // Bump the version on every IntelisCommands.vsct change (J1): VS re-merges menus and default key bindings only when it changes.
    [ProvideMenuResource("Menus.ctmenu", 4)]
    [ProvideOptionPage(typeof(GeneralOptionsPage), "SSMSIntellis", "General", 0, 0, true)]
    public sealed class IntelisPackage : AsyncPackage
    {
        public const string PackageGuidString = "6f3b2c1e-8d4a-4b7e-9c52-1a7e3d9f0b64";

        internal static string SsmsVersionText = "unknown";
        private static int _sqlPrompt;

        internal static bool SqlPromptSeen => Volatile.Read(ref _sqlPrompt) != 0;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;
            string disabledReason = null;
            try
            {
                LoadMarker.Write("SsmsIntelis", typeof(IntelisPackage).Assembly);
                Guards.InstallSqlClientResolver();

                Version ssms = Guards.ReadSsmsVersion(out string source);
                SsmsVersionText = (ssms?.ToString() ?? "unknown") + " (" + source + ")";
                Version mem = Guards.LoadedSystemMemory();
                Log.Info("package-init\tssms=" + SsmsVersionText + "\tsystemMemory=" + mem + "\tasm=" + typeof(IntelisPackage).Assembly.GetName().Version);

                if (ssms == null || ssms < Guards.MinimumSsms)
                    disabledReason = "SSMSIntellis needs SSMS 22.3 or later (found " + SsmsVersionText + "). It is disabled.";
                else if (mem == null || mem < Guards.MinimumSystemMemory)
                    disabledReason = "SSMSIntellis needs System.Memory " + Guards.MinimumSystemMemory + " or later (found " + (mem?.ToString() ?? "none") + "). It is disabled.";

                if (disabledReason == null)
                {
                    // Options first: the metadata connection filter is fixed when the tracker is created.
                    await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                    LoadOptions();
                    await System.Threading.Tasks.TaskScheduler.Default;
                    IntelisRuntime.InitTracker();
                    IntelisRuntime.InitSnippets();
                    IntelisRuntime.InitUsage();
                    IntelisRuntime.Enable();
                    _ = System.Threading.Tasks.Task.Run(() => SsmsIntelis.Host.Completion.Warmup.Run());
                    var missing = GlyphMap.MissingKinds();
                    if (missing.Count > 0) Log.Error("GlyphMap", new InvalidOperationException("no moniker for kinds: " + string.Join(",", missing)));
                    WatchSqlPrompt();
                }
                else
                {
                    IntelisRuntime.Disable();
                    Log.Info("disabled\t" + disabledReason);
                }
            }
            catch (Exception ex)
            {
                IntelisRuntime.Disable();
                Log.Error("IntelisPackage.InitializeAsync(bg)", ex);
            }

            try
            {
                var mcs = await GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                if (mcs != null)
                {
                    DiagnosticsCommand.Register(mcs, this);
                    IntelisCommands.Register(mcs, OptionsPage, this);
                }

                if (disabledReason == null)
                {
                    StatusPresenter.Start();
                    UiStallWatch.Start();
                    ConnectionBridge.Start(JoinableTaskFactory);
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                    _ = JoinableTaskFactory.RunAsync(() => IntelisCommands.CheckChordsAsync(JoinableTaskFactory));
#pragma warning restore VSSDK007
                }

                if (disabledReason != null) await ShowInfoBarAsync(disabledReason);
                else if (SqlPromptSeen) await ShowSqlPromptInfoBarAsync();
            }
            catch (Exception ex)
            {
                Log.Error("IntelisPackage.InitializeAsync(ui)", ex);
            }
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing)
                {
                    IntelisRuntime.DisposeSnippets();
                    IntelisRuntime.DisposeUsage();
                }
            }
            catch (Exception ex)
            {
                Log.Error("IntelisPackage.Dispose", ex);
            }

            base.Dispose(disposing);
        }

        /// <summary>UI thread: our options page (DialogPage storage under this package only).</summary>
        private GeneralOptionsPage OptionsPage()
        {
            try { return (GeneralOptionsPage)GetDialogPage(typeof(GeneralOptionsPage)); }
            catch (Exception ex) { Log.Error("IntelisPackage.OptionsPage", ex); return null; }
        }

        private void LoadOptions()
        {
            var page = OptionsPage();
            if (page != null) IntelisRuntime.SetOptions(page.ToOptions());
        }

        private static int _sqlPromptBarShown;

        /// <summary>D-026.6: detect SQL Prompt by loaded assembly name only; never read or write its settings.</summary>
        private void WatchSqlPrompt()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (s, e) =>
            {
                try
                {
                    if (SqlPromptSeen || !Guards.IsSqlPrompt(e.LoadedAssembly.GetName())) return;
                    Interlocked.Exchange(ref _sqlPrompt, 1);
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                    _ = JoinableTaskFactory.RunAsync(ShowSqlPromptInfoBarAsync);
#pragma warning restore VSSDK007
                }
                catch (Exception ex)
                {
                    Log.Error("IntelisPackage.AssemblyLoad", ex);
                }
            };

            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (Guards.IsSqlPrompt(a.GetName())) { Interlocked.Exchange(ref _sqlPrompt, 1); break; }
            }
        }

        private async Task ShowSqlPromptInfoBarAsync()
        {
            if (Interlocked.Exchange(ref _sqlPromptBarShown, 1) != 0) return;
            Log.Info("sql-prompt-detected");
            await ShowInfoBarAsync("SQL Prompt is installed. Both SQL Prompt and SSMSIntellis may show suggestions; " +
                                   "turn off SQL Prompt suggestions or SSMSIntellis if you see two lists.");
        }

        private async Task ShowInfoBarAsync(string text)
        {
            try
            {
                var shell = await GetServiceAsync(typeof(SVsShell)) as IVsShell;
                var factory = await GetServiceAsync(typeof(SVsInfoBarUIFactory)) as IVsInfoBarUIFactory;
                await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                if (shell == null || factory == null) return;
                if (shell.GetProperty((int)__VSSPROPID7.VSSPROPID_MainWindowInfoBarHost, out object hostObj) != 0) return;
                if (!(hostObj is IVsInfoBarHost host)) return;
                host.AddInfoBar(factory.CreateInfoBar(new InfoBarModel(text, KnownMonikers.StatusInformation, isCloseButtonVisible: true)));
            }
            catch (Exception ex)
            {
                Log.Error("IntelisPackage.ShowInfoBar", ex);
            }
        }
    }
}
