using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using EnvDTE;
using EnvDTE80;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Connection
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "c93f6e27-4d5b-4a0c-9f72-1e6d0b8a4c53";

        private ConnectionMonitor _monitor;

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                // Background thread: all disk I/O here.
                LoadMarker.Write("Spike.Connection", typeof(SpikePackage).Assembly);
                SpikeLog.Write("package-init",
                    "asm=" + typeof(SpikePackage).Assembly.GetName().Version +
                    "\tinstallationVersion=" + ReadInstallationVersion() +
                    "\tprocessArch=" + RuntimeInformation.ProcessArchitecture +
                    "\tsqlWorkbenchInterfaces=" + Reflect.DescribeLoaded("SqlWorkbench.Interfaces") +
                    "\tlog=" + SpikeLog.FilePath);
                ActivityLog.TryLogInformation("Spike.Connection", "loaded 0.0.1.0");
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(bg)", ex);
            }

            try
            {
                var monSelObj = await GetServiceAsync(typeof(SVsShellMonitorSelection));
                var uiShellObj = await GetServiceAsync(typeof(SVsUIShell));
                var dteObj = await GetServiceAsync(typeof(DTE));

                await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
                SpikeLog.SetUiThread(System.Threading.Thread.CurrentThread.ManagedThreadId);
                _monitor = ConnectionMonitor.Start(this, monSelObj as IVsMonitorSelection, uiShellObj as IVsUIShell, dteObj as DTE2);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Guard.Report("InitializeAsync(ui)", ex);
            }
        }

        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing) _monitor?.Dispose();
            }
            catch
            {
                // never throw on shutdown
            }
            base.Dispose(disposing);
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
