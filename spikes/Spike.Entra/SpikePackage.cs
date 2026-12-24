using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using Task = System.Threading.Tasks.Task;

namespace Spike.Entra
{
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [ProvideBindingPath]
    [Guid(SpikePackage.PackageGuidString)]
    [ProvideAutoLoad(Microsoft.VisualStudio.VSConstants.UICONTEXT.NoSolution_string, PackageAutoLoadFlags.BackgroundLoad)]
    public sealed class SpikePackage : AsyncPackage
    {
        public const string PackageGuidString = "d14a7f38-5e6c-4b1d-8a83-2f7e1c9b5d64";

        protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            await System.Threading.Tasks.TaskScheduler.Default;

            try
            {
                LoadMarker.Write("Spike.Entra", typeof(SpikePackage).Assembly);
                ActivityLog.TryLogInformation("Spike.Entra", "loaded 0.0.1.0");
            }
            catch (Exception ex)
            {
                ActivityLog.TryLogError("Spike.Entra", ex.ToString());
            }
        }
    }
}
