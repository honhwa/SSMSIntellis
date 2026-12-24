using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.OLE.Interop;
using Microsoft.VisualStudio.Shell;

namespace Spike.Suppression
{
    /// <summary>
    /// Chain-order evidence. IVsTextView.AddCommandFilter inserts at the head of the chain and returns the previous head.
    /// Adding a throw-away probe filter therefore tells us who is at the head right now: if it is not our filter,
    /// something (e.g. the SQL language service's view filter) was inserted after us and sees commands first.
    /// The probe is removed immediately. Never called from inside Exec.
    /// </summary>
    internal static class ChainProbe
    {
        public static void Schedule(ViewState st, int delayMs, string reason)
        {
#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
            _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
            {
                try
                {
                    await Task.Delay(delayMs).ConfigureAwait(false);
                    await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                    ProbeNow(st, reason);
                }
                catch (Exception ex)
                {
                    Guard.Report("ChainProbe.Schedule", ex);
                }
            });
#pragma warning restore VSSDK007
        }

        public static void ProbeNow(ViewState st, string reason)
        {
            try
            {
                ThreadHelper.ThrowIfNotOnUIThread();
                if (st == null || st.Closed || st.Filter == null) return;

                bool head = IsOursHead(st, out string headType, out int hr);
                st.LastProbe = reason + ":" + (head ? "head" : "NOT-head");
                SpikeLog.Write("chain-probe",
                    "view=" + st.Id + "\treason=" + reason + "\toursIsHead=" + (head ? "1" : "0") +
                    "\theadType=" + headType + "\tnextType=" + Describe(st.Filter.Next) + "\thr=0x" + hr.ToString("X8") +
                    "\treattachCount=" + st.ReattachCount + "\tmode=" + SpikeState.EffectiveName);

                if (!head && hr == VSConstants.S_OK && SpikeState.AutoReattach)
                {
                    Reattach(st, reason);
                }
            }
            catch (Exception ex)
            {
                Guard.Report("ChainProbe.ProbeNow", ex);
            }
        }

        /// <summary>Re-attach strategy: remove our filter and add it again so it is back at the head.</summary>
        private static void Reattach(ViewState st, string reason)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            string oldNext = Describe(st.Filter.Next);
            int hrRemove = st.VsView.RemoveCommandFilter(st.Filter);
            int hrAdd = st.VsView.AddCommandFilter(st.Filter, out IOleCommandTarget next);
            if (hrAdd == VSConstants.S_OK && next != null)
            {
                st.Filter.Next = next;
            }

            st.ReattachCount++;
            bool headNow = IsOursHead(st, out string headType, out int hr);
            SpikeLog.Write("chain-reattach",
                "view=" + st.Id + "\treason=" + reason + "\thrRemove=0x" + hrRemove.ToString("X8") + "\thrAdd=0x" + hrAdd.ToString("X8") +
                "\toldNext=" + oldNext + "\tnewNext=" + Describe(st.Filter.Next) +
                "\toursIsHeadAfter=" + (headNow ? "1" : "0") + "\theadType=" + headType + "\treattachCount=" + st.ReattachCount);
        }

        private static bool IsOursHead(ViewState st, out string headType, out int hr)
        {
            var probe = new NoopTarget();
            hr = st.VsView.AddCommandFilter(probe, out IOleCommandTarget head);
            headType = Describe(head);
            try
            {
                return hr == VSConstants.S_OK && SameComIdentity(head, st.Filter);
            }
            finally
            {
                if (hr == VSConstants.S_OK) st.VsView.RemoveCommandFilter(probe);
            }
        }

        public static bool SameComIdentity(object a, object b)
        {
            if (ReferenceEquals(a, b)) return true;
            if (a == null || b == null) return false;
            IntPtr pa = IntPtr.Zero, pb = IntPtr.Zero;
            try
            {
                pa = Marshal.GetIUnknownForObject(a);
                pb = Marshal.GetIUnknownForObject(b);
                return pa == pb;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (pa != IntPtr.Zero) Marshal.Release(pa);
                if (pb != IntPtr.Zero) Marshal.Release(pb);
            }
        }

        public static string Describe(object target)
        {
            if (target == null) return "<null>";
            try
            {
                if (target is SuppressionFilter f) return "SuppressionFilter#" + f.ViewId;
                var t = target.GetType();
                if (!t.IsCOMObject) return t.FullName;
                // Native/COM: try the type library class name; fall back to the RCW type.
                string cls = System.ComponentModel.TypeDescriptor.GetClassName(target);
                return "COM:" + (cls ?? t.FullName);
            }
            catch (Exception ex)
            {
                return "<describe err " + ex.GetType().Name + ">";
            }
        }

        private sealed class NoopTarget : IOleCommandTarget
        {
            public int QueryStatus(ref Guid pguidCmdGroup, uint cCmds, OLECMD[] prgCmds, IntPtr pCmdText)
                => (int)Microsoft.VisualStudio.OLE.Interop.Constants.OLECMDERR_E_NOTSUPPORTED;

            public int Exec(ref Guid pguidCmdGroup, uint nCmdID, uint nCmdexecopt, IntPtr pvaIn, IntPtr pvaOut)
                => (int)Microsoft.VisualStudio.OLE.Interop.Constants.OLECMDERR_E_NOTSUPPORTED;
        }
    }
}
