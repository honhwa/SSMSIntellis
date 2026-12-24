using System;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;
using SsmsIntelis.Core.Completion;
using SsmsIntelis.Host.Editing;
using SsmsIntelis.Vsix.Infrastructure;

namespace SsmsIntelis.Vsix.Editor
{
    /// <summary>
    /// Per-view adapter for Host's <see cref="PlaceholderSession"/> (phase4 §6, SSMS-004): one edge-inclusive tracking span per stop and
    /// a tracking point for the final caret. It only executes Host steps (select stop, move caret, end); the key and caret rules are
    /// Host's (<see cref="PlaceholderRules"/>). UI thread only. No highlight adornment in v1.0.
    /// </summary>
    internal sealed class PlaceholderAdapter
    {
        private readonly ITextView _view;
        private PlaceholderSession _session;
        private ITextBuffer _buffer;
        private ITrackingSpan[] _stops;
        private ITrackingPoint _final;
        private bool _moving;
        private bool _yieldLogged;

        public PlaceholderAdapter(ITextView view) { _view = view; }

        public bool IsActive => _session != null && _session.IsActive;

        /// <summary>
        /// Starts a session for a plan just applied at <paramref name="start"/> in <paramref name="snapshot"/>. Returns true when a
        /// session with stops started; false when the plan has no stops (the caret was put at the plan's final position).
        /// </summary>
        public bool Start(ITextSnapshot snapshot, int start, InsertPlan plan)
        {
            int count = plan.Placeholders.Count;
            var finalPoint = new SnapshotPoint(snapshot, Clamp(snapshot, start + plan.CaretOffset));
            PlaceholderSession session = PlaceholderSession.Start(count, out SessionStep first);
            if (session == null)
            {
                // No stops (function "()", snippet without fields): only the caret moves. An outer session (e.g. a function
                // committed inside a VALUES stop) stays active as long as the caret is inside one of its stops.
                MoveCaret(finalPoint);
                return false;
            }

            End("restart"); // no nesting in v1.0: a new plan with stops replaces the current session
            _buffer = snapshot.TextBuffer;
            _final = snapshot.CreateTrackingPoint(finalPoint.Position, PointTrackingMode.Positive);

            _stops = new ITrackingSpan[count];
            for (int i = 0; i < count; i++)
            {
                PlaceholderSpan p = plan.Placeholders[i];
                int s = Clamp(snapshot, start + p.Start);
                int e = Clamp(snapshot, start + p.End);
                _stops[i] = snapshot.CreateTrackingSpan(Span.FromBounds(s, e), SpanTrackingMode.EdgeInclusive);
            }

            _session = session;
            _yieldLogged = false;
            _view.Caret.PositionChanged += OnCaretMoved;
            Execute(first);
            return true;
        }

        /// <summary>Executes Host's step for a key the rules let us take. Returns true when the key was consumed.</summary>
        public bool OnKey(SessionKey key)
        {
            if (!IsActive) return false;
            SessionStep step = _session.OnKey(key);
            Execute(step);
            return step.Handled;
        }

        /// <summary>One log line per session when Tab is left to a visible Copilot suggestion.</summary>
        public void NoteTabYield(string owner)
        {
            if (_yieldLogged) return;
            _yieldLogged = true;
            Log.Info("placeholder-tab-yield\towner=" + (owner ?? "unknown"));
        }

        /// <summary>Ends the session (view/buffer closed, disabled, a new plan). Safe to call when idle.</summary>
        public void End(string reason)
        {
            if (_session == null) return;
            try
            {
                _view.Caret.PositionChanged -= OnCaretMoved;
                if (_session.IsActive) _session.CaretLeft();
            }
            catch (Exception ex)
            {
                Log.Error("PlaceholderAdapter.End(" + reason + ")", ex);
            }
            finally
            {
                _session = null;
                _stops = null;
                _final = null;
                _buffer = null;
            }
        }

        private void Execute(SessionStep step)
        {
            switch (step.Action)
            {
                case SessionAction.SelectStop:
                    SelectStop(step.StopIndex);
                    break;
                case SessionAction.MoveCaretToFinal:
                    if (_final != null) MoveCaret(_final.GetPoint(_buffer.CurrentSnapshot));
                    break;
            }

            if (step.Ended) End("ended");
        }

        private void SelectStop(int index)
        {
            if (_stops == null || index < 0 || index >= _stops.Length) return;
            SnapshotSpan span = _stops[index].GetSpan(_buffer.CurrentSnapshot);
            SnapshotSpan? viewSpan = ToView(span);
            if (!viewSpan.HasValue) { End("unmappable"); return; }
            _moving = true;
            try
            {
                _view.Selection.Select(viewSpan.Value, isReversed: false);
                _view.Caret.MoveTo(viewSpan.Value.End);
                _view.ViewScroller.EnsureSpanVisible(viewSpan.Value);
            }
            finally
            {
                _moving = false;
            }
        }

        private void MoveCaret(SnapshotPoint point)
        {
            SnapshotSpan? v = ToView(new SnapshotSpan(point, 0));
            if (!v.HasValue) return;
            _moving = true;
            try
            {
                _view.Selection.Clear();
                _view.Caret.MoveTo(v.Value.Start);
                _view.ViewScroller.EnsureSpanVisible(v.Value);
            }
            finally
            {
                _moving = false;
            }
        }

        private void OnCaretMoved(object sender, CaretPositionChangedEventArgs e)
        {
            try
            {
                if (_moving || !IsActive) return;
                SnapshotPoint? caret = e.NewPosition.Point.GetPoint(_buffer, PositionAffinity.Successor);
                if (!caret.HasValue) { End("caret-other-buffer"); return; }
                ITextSnapshot snap = caret.Value.Snapshot;
                var ranges = new TextRange[_stops.Length];
                for (int i = 0; i < ranges.Length; i++)
                {
                    Span s = _stops[i].GetSpan(snap).Span;
                    ranges[i] = new TextRange(s.Start, s.End);
                }

                if (!PlaceholderRules.CaretInside(caret.Value.Position, ranges, _final.GetPosition(snap))) End("caret-left");
            }
            catch (Exception ex)
            {
                Log.Error("PlaceholderAdapter.OnCaretMoved", ex);
                End("error");
            }
        }

        private SnapshotSpan? ToView(SnapshotSpan span)
        {
            if (span.Snapshot.TextBuffer == _view.TextBuffer) return span;
            var mapped = _view.BufferGraph.MapUpToBuffer(span, SpanTrackingMode.EdgeInclusive, _view.TextBuffer);
            return mapped.Count > 0 ? mapped[0] : (SnapshotSpan?)null;
        }

        private static int Clamp(ITextSnapshot s, int p) => p < 0 ? 0 : (p > s.Length ? s.Length : p);
    }
}
