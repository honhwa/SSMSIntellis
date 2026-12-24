using System;
using System.ComponentModel.Design;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Threading;
using SsmsIntelis.Host.Diagnostics;
using SsmsIntelis.Vsix.Completion;
using SsmsIntelis.Vsix.Infrastructure;
using Task = System.Threading.Tasks.Task;

namespace SsmsIntelis.Vsix.Commands
{
    /// <summary>Tools > SSMS Intelis > Write diagnostics: LatencyRecorder.Format() and counters to %LOCALAPPDATA%\SsmsIntelis\diag (background thread).</summary>
    internal static class DiagnosticsCommand
    {
        public static readonly Guid CommandSet = new Guid("b2e8c4a1-6d3f-4e97-8a15-c0f9d2e7b358");
        public const int CmdWriteDiagnostics = 0x0100;

        public static string Directory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SsmsIntelis", "diag");

        public static void Register(OleMenuCommandService mcs, AsyncPackage package)
        {
            var cmd = new OleMenuCommand((s, e) =>
            {
                try
                {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                    _ = package.JoinableTaskFactory.RunAsync(() => WriteAsync(package));
#pragma warning restore VSSDK007
                }
                catch (Exception ex)
                {
                    Log.Error("DiagnosticsCommand", ex);
                }
            }, new CommandID(CommandSet, CmdWriteDiagnostics));
            mcs.AddCommand(cmd);
        }

        private static async Task WriteAsync(AsyncPackage package)
        {
            string path = null;
            try
            {
                await System.Threading.Tasks.TaskScheduler.Default;
                var sb = new StringBuilder();
                sb.AppendLine("SsmsIntelis diagnostics " + DateTime.UtcNow.ToString("o"));
                sb.AppendLine("ssms=" + IntelisPackage.SsmsVersionText + "\tenabled=" + (IntelisRuntime.Enabled ? 1 : 0) +
                              "\tsqlPrompt=" + (IntelisPackage.SqlPromptSeen ? 1 : 0) + "\terrors=" + Log.ErrorCount);
                sb.AppendLine("sessionsWithItems=" + Volatile.Read(ref IntelisRuntime.SessionsWithItems) +
                              "\tcommitted=" + Volatile.Read(ref IntelisRuntime.SessionsCommitted) +
                              "\tshortLivedUncommitted(<1s)=" + Volatile.Read(ref IntelisRuntime.SessionsShortLived));
                sb.AppendLine("typecharSelfStarts=" + Volatile.Read(ref IntelisRuntime.TypecharSelfStarts) +
                              "\tforeignInvokes=" + Volatile.Read(ref IntelisRuntime.ForeignInvokes) +
                              "\tdigitDismissals=" + Volatile.Read(ref IntelisRuntime.DigitDismissals) +
                              "\tfirstSessionRestarts=" + Volatile.Read(ref IntelisRuntime.FirstSessionRestarts));
                sb.AppendLine("chordFree=" + (IntelisRuntime.FreeChords ?? "(not checked yet)"));
                var dismissers = new System.Collections.Generic.List<string>();
                foreach (var kv in IntelisRuntime.ShortLivedDismissers) dismissers.Add(kv.Key + ":" + kv.Value);
                dismissers.Sort(StringComparer.Ordinal);
                sb.AppendLine("shortLivedDismissers=" + string.Join(",", dismissers));
                sb.AppendLine("glyphMissingKinds=" + string.Join(",", GlyphMap.MissingKinds()));
                sb.AppendLine();
                sb.Append(LatencyRecorder.Shared.Format());

                System.IO.Directory.CreateDirectory(Directory);
                path = Path.Combine(Directory, "latency-" + DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'") + ".txt");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
                Log.Info("diagnostics-written\t" + path);
            }
            catch (Exception ex)
            {
                Log.Error("DiagnosticsCommand.Write", ex);
                return;
            }

            try
            {
                object svc = await package.GetServiceAsync(typeof(SVsStatusbar));
                await package.JoinableTaskFactory.SwitchToMainThreadAsync();
                (svc as IVsStatusbar)?.SetText("SSMSIntellis: diagnostics written to " + path);
            }
            catch (Exception ex)
            {
                Log.Error("DiagnosticsCommand.Status", ex);
            }
        }
    }
}
