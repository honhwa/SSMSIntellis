namespace SsmsIntelis.Host.Editing
{
    /// <summary>A key the placeholder session may consume.</summary>
    public enum SessionKey
    {
        /// <summary>Tab: next stop (wraps).</summary>
        Tab,
        /// <summary>Shift+Tab: previous stop (wraps).</summary>
        ShiftTab,
        /// <summary>Enter: next stop; on the last stop moves the caret to the final position and ends.</summary>
        Enter,
        /// <summary>Escape: ends the session, the caret stays.</summary>
        Escape,
    }

    /// <summary>What the host must do after a session step.</summary>
    public enum SessionAction
    {
        /// <summary>Nothing (the session had already ended, the key was not consumed).</summary>
        None,
        /// <summary>Select the stop at <see cref="SessionStep.StopIndex"/>.</summary>
        SelectStop,
        /// <summary>Put the caret at the plan's final position (the session ended).</summary>
        MoveCaretToFinal,
        /// <summary>Nothing to move; the session ended.</summary>
        End,
    }

    /// <summary>Result of one session step.</summary>
    public readonly struct SessionStep
    {
        /// <summary>Creates a step.</summary>
        public SessionStep(SessionAction action, int stopIndex, bool ended, bool handled)
        {
            Action = action;
            StopIndex = stopIndex;
            Ended = ended;
            Handled = handled;
        }

        /// <summary>What to do.</summary>
        public SessionAction Action { get; }
        /// <summary>The stop to select for <see cref="SessionAction.SelectStop"/>, else -1.</summary>
        public int StopIndex { get; }
        /// <summary>The session is over after this step.</summary>
        public bool Ended { get; }
        /// <summary>The key was consumed (false: let the editor handle it).</summary>
        public bool Handled { get; }
    }

    /// <summary>
    /// Host-free state machine of tab stops (phase4 §6). It owns stop indexes only: the Vsix keeps tracking spans and the final
    /// caret point. Not thread-safe; use on the UI thread.
    /// </summary>
    public sealed class PlaceholderSession
    {
        private int _current;

        private PlaceholderSession(int stopCount)
        {
            StopCount = stopCount;
        }

        /// <summary>
        /// Starts a session. With no stops returns null (the caller puts the caret at the plan's CaretOffset). Otherwise the
        /// session is active with stop 0 current and <paramref name="first"/> says to select it.
        /// </summary>
        public static PlaceholderSession? Start(int stopCount, out SessionStep first)
        {
            if (stopCount <= 0)
            {
                first = new SessionStep(SessionAction.None, -1, true, false);
                return null;
            }

            first = new SessionStep(SessionAction.SelectStop, 0, false, true);
            return new PlaceholderSession(stopCount);
        }

        /// <summary>Number of tab stops.</summary>
        public int StopCount { get; }

        /// <summary>Index of the current stop.</summary>
        public int Current => _current;

        /// <summary>False once the session ended.</summary>
        public bool IsActive { get; private set; } = true;

        /// <summary>Applies a key.</summary>
        public SessionStep OnKey(SessionKey key)
        {
            if (!IsActive) return new SessionStep(SessionAction.None, -1, true, false);
            switch (key)
            {
                case SessionKey.Tab:
                    return Select((_current + 1) % StopCount);
                case SessionKey.ShiftTab:
                    return Select((_current + StopCount - 1) % StopCount);
                case SessionKey.Enter:
                    if (_current == StopCount - 1)
                    {
                        IsActive = false;
                        return new SessionStep(SessionAction.MoveCaretToFinal, -1, true, true);
                    }

                    return Select(_current + 1);
                case SessionKey.Escape:
                    IsActive = false;
                    return new SessionStep(SessionAction.End, -1, true, true);
                default:
                    return new SessionStep(SessionAction.None, -1, false, false);
            }
        }

        /// <summary>The caret left every stop and the final point (or the view closed): ends the session.</summary>
        public SessionStep CaretLeft()
        {
            IsActive = false;
            return new SessionStep(SessionAction.End, -1, true, false);
        }

        private SessionStep Select(int index)
        {
            _current = index;
            return new SessionStep(SessionAction.SelectStop, index, false, true);
        }
    }
}
