using System;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.TextManager.Interop;

namespace Spike.Copilot
{
    /// <summary>
    /// PROVISIONAL view predicate. SPIKE-001 (attach predicate, gate G-2) is not accepted yet; the main session authorized
    /// this early start on the legacy SQL language service GUID read via IVsTextBuffer.GetLanguageServiceID.
    /// Everything that decides "is this a T-SQL query view" goes through <see cref="IsSqlQueryView"/> only, so the
    /// SPIKE-001 result can be swapped in here without touching the filter or the ghost-text tracker.
    /// </summary>
    internal static class ViewPredicate
    {
        /// <summary>RadLangSvc.pkgdef: Languages\Language Services\SQL = {c4d96929-a9b0-42cc-b3e0-adac0435d7f2}.</summary>
        public static readonly Guid SqlLanguageServiceGuid = new Guid("c4d96929-a9b0-42cc-b3e0-adac0435d7f2");

        public const string Name = "provisional-ls-guid-c4d96929";

        public static bool IsSqlQueryView(IVsTextView view, out string evidence)
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            evidence = "pred=" + Name;
            if (view == null)
            {
                evidence += "\tls=<null view>";
                return false;
            }

            if (view.GetBuffer(out IVsTextLines lines) != VSConstants.S_OK || lines == null)
            {
                evidence += "\tls=<no buffer>";
                return false;
            }

            int hr = ((IVsTextBuffer)lines).GetLanguageServiceID(out Guid ls);
            evidence += "\tls=" + (hr == VSConstants.S_OK ? ls.ToString("B") : "<hr 0x" + hr.ToString("X8") + ">");

            // Guid equality is a value (ordinal) comparison; no culture-sensitive string compare involved.
            return hr == VSConstants.S_OK && ls == SqlLanguageServiceGuid;
        }
    }
}
