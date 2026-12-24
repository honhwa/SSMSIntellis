using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Language.Intellisense;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Utilities;
using SsmsIntelis.Vsix.Editor;
using SsmsIntelis.Vsix.Infrastructure;

#pragma warning disable CS0618 // the legacy completion presenter is what the SQL language service uses

namespace SsmsIntelis.Vsix.Suppression
{
    /// <summary>
    /// R2 (SPIKE-002, D-026.2): for tracked SQL views and only while enabled, the native (legacy) completion session gets
    /// a presenter with no UI and is dismissed on the next UI turn. Quick info / signature help / squiggles are untouched,
    /// and async sessions (ours) are never dismissed here. Disabled → returns null, the default presenter shows (P-22).
    /// </summary>
    [Export(typeof(IIntellisensePresenterProvider))]
    [Name("SsmsIntelis.SilentCompletionPresenter")]
    [Order(Before = "Default Completion Presenter")]
    [ContentType("SQL")]
    internal sealed class SilentPresenterProvider : IIntellisensePresenterProvider
    {
        public IIntellisensePresenter TryCreateIntellisensePresenter(IIntellisenseSession session)
        {
            try
            {
                if (!IntelisRuntime.Enabled || !(session is ICompletionSession completion)) return null;
                if (ViewSession.Of(session.TextView) == null) return null;

#pragma warning disable VSSDK007 // fire-and-forget by design; the body catches and logs everything
                _ = ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
                {
                    try
                    {
                        await Task.Yield();
                        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
                        if (!completion.IsDismissed) completion.Dismiss();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("SilentPresenter.Dismiss", ex);
                    }
                });
#pragma warning restore VSSDK007
                return new SilentPresenter(session);
            }
            catch (Exception ex)
            {
                Log.Error("SilentPresenterProvider", ex);
                return null;
            }
        }

        private sealed class SilentPresenter : IIntellisensePresenter
        {
            public SilentPresenter(IIntellisenseSession session) { Session = session; }
            public IIntellisenseSession Session { get; }
        }
    }
}
