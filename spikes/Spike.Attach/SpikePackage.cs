using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TextManager.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Attach
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "a41c7e2d-5b93-4f68-9d0e-3c7f1b5a8e26";

        private DteWatcher _dteWatcher;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                // Background thread: all disk I/O here.
                LoadMarker.Write("Spike.Attach", typeof(SpikePackage).Assembly);
                SpikeLog.Write("package-init",
                    "asm=" + typeof(SpikePackage).Assembly.GetName().Version +
                    "\tinstallationVersion=" + ReadInstallationVersion() +
                    "\tprocessArch=" + RuntimeInformation.ProcessArchitecture +
                    "\tlog=" + SpikeLog.FilePath);
                ActivityLog.TryLogInformation("Spike.Attach", "loaded 0.0.1.0");
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(bg)", ex);
            }

            try
            {
                var mef = await GetServiceAsync(typeof(SComponentModel)) as IComponentModel;
                var tm = await GetServiceAsync(typeof(SVsTextManager)) as IVsTextManager;
                var dteObj = await GetServiceAsync(typeof(DTE));

                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                if (dteObj is DTE2 dte)
                {
                    _dteWatcher = DteWatcher.Start(this, dte, mef, tm);
                }
                else
                {
                    SpikeLog.Write("dte-unavailable", "type=" + (dteObj?.GetType().FullName ?? "<null>"));
                }
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(ui)", ex);
            }
        }

        private static string ReadInstallationVersion()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                string exe = Path.GetFileNameWithoutExtension(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName);
                string ini = Path.Combine(dir, exe + ".isolation.ini");
                if (!File.Exists(ini)) return "<no " + exe + ".isolation.ini>";
                foreach (var line in File.ReadAllLines(ini))
                {
                    if (line.StartsWith("InstallationVersion=", StringComparison.Ordinal))
                        return line.Substring("InstallationVersion=".Length).Trim();
                }
                return "<not in ini>";
            }
            catch (Exception ex)
            {
                return "<err " + ex.GetType().Name + ">";
            }
        }
    }
}
