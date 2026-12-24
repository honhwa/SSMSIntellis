using SsmsIntelis.Host.Editing;
using Xunit;

namespace SsmsIntelis.Host.Tests.Phase4.Editing
{
    public class PlaceholderSessionTests
    {
        private static PlaceholderSession Start(int n)
        {
            PlaceholderSession s = PlaceholderSession.Start(n, out SessionStep first);
            Assert.NotNull(s);
            Assert.Equal(SessionAction.SelectStop, first.Action);
            Assert.Equal(0, first.StopIndex);
            Assert.False(first.Ended);
            return s;
        }

        private static void Select(SessionStep st, int index)
        {
            Assert.Equal(SessionAction.SelectStop, st.Action);
            Assert.Equal(index, st.StopIndex);
            Assert.True(st.Handled);
            Assert.False(st.Ended);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public void No_stops_gives_no_session(int n)
        {
            PlaceholderSession s = PlaceholderSession.Start(n, out SessionStep first);
            Assert.Null(s);
            Assert.True(first.Ended);
            Assert.False(first.Handled);
            Assert.Equal(SessionAction.None, first.Action);
        }

        [Fact]
        public void Start_selects_stop_zero()
        {
            PlaceholderSession s = Start(3);
            Assert.Equal(0, s.Current);
            Assert.Equal(3, s.StopCount);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void Tab_walks_and_wraps()
        {
            PlaceholderSession s = Start(3);
            Select(s.OnKey(SessionKey.Tab), 1);
            Select(s.OnKey(SessionKey.Tab), 2);
            Select(s.OnKey(SessionKey.Tab), 0);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void ShiftTab_from_first_wraps_to_last()
        {
            PlaceholderSession s = Start(3);
            Select(s.OnKey(SessionKey.ShiftTab), 2);
            Select(s.OnKey(SessionKey.ShiftTab), 1);
            Select(s.OnKey(SessionKey.ShiftTab), 0);
        }

        [Fact]
        public void Tab_then_ShiftTab_returns()
        {
            PlaceholderSession s = Start(4);
            Select(s.OnKey(SessionKey.Tab), 1);
            Select(s.OnKey(SessionKey.ShiftTab), 0);
            Assert.Equal(0, s.Current);
        }

        [Fact]
        public void Enter_advances_until_last_then_moves_to_final_and_ends()
        {
            PlaceholderSession s = Start(3);
            Select(s.OnKey(SessionKey.Enter), 1);
            Select(s.OnKey(SessionKey.Enter), 2);
            SessionStep st = s.OnKey(SessionKey.Enter);
            Assert.Equal(SessionAction.MoveCaretToFinal, st.Action);
            Assert.True(st.Ended);
            Assert.True(st.Handled);
            Assert.False(s.IsActive);
        }

        [Fact]
        public void Enter_on_single_stop_goes_to_final()
        {
            PlaceholderSession s = Start(1);
            SessionStep st = s.OnKey(SessionKey.Enter);
            Assert.Equal(SessionAction.MoveCaretToFinal, st.Action);
            Assert.True(st.Ended);
        }

        [Fact]
        public void Tab_on_single_stop_stays_on_it()
        {
            PlaceholderSession s = Start(1);
            Select(s.OnKey(SessionKey.Tab), 0);
            Select(s.OnKey(SessionKey.ShiftTab), 0);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void Escape_ends_without_moving()
        {
            PlaceholderSession s = Start(3);
            SessionStep st = s.OnKey(SessionKey.Escape);
            Assert.Equal(SessionAction.End, st.Action);
            Assert.True(st.Ended);
            Assert.True(st.Handled);
            Assert.False(s.IsActive);
        }

        [Fact]
        public void Escape_after_some_tabs_ends()
        {
            PlaceholderSession s = Start(3);
            s.OnKey(SessionKey.Tab);
            Assert.Equal(SessionAction.End, s.OnKey(SessionKey.Escape).Action);
        }

        [Theory]
        [InlineData(SessionKey.Tab)]
        [InlineData(SessionKey.ShiftTab)]
        [InlineData(SessionKey.Enter)]
        [InlineData(SessionKey.Escape)]
        public void Keys_after_end_are_not_handled(SessionKey key)
        {
            PlaceholderSession s = Start(2);
            s.OnKey(SessionKey.Escape);
            SessionStep st = s.OnKey(key);
            Assert.Equal(SessionAction.None, st.Action);
            Assert.False(st.Handled);
            Assert.True(st.Ended);
        }

        [Fact]
        public void CaretLeft_ends_and_does_not_consume_a_key()
        {
            PlaceholderSession s = Start(2);
            SessionStep st = s.CaretLeft();
            Assert.Equal(SessionAction.End, st.Action);
            Assert.True(st.Ended);
            Assert.False(st.Handled);
            Assert.False(s.IsActive);
        }

        [Fact]
        public void Large_session_walks_all_stops_in_order()
        {
            PlaceholderSession s = Start(10);
            for (int i = 1; i < 10; i++) Select(s.OnKey(SessionKey.Tab), i);
            Select(s.OnKey(SessionKey.Tab), 0);
        }

        [Fact]
        public void Enter_after_wrap_from_last_via_Tab_needs_the_last_stop_again()
        {
            PlaceholderSession s = Start(2);
            Select(s.OnKey(SessionKey.Tab), 1);
            Select(s.OnKey(SessionKey.Tab), 0);
            Select(s.OnKey(SessionKey.Enter), 1);
            Assert.Equal(SessionAction.MoveCaretToFinal, s.OnKey(SessionKey.Enter).Action);
        }

        [Fact]
        public void Unknown_key_is_ignored()
        {
            PlaceholderSession s = Start(2);
            SessionStep st = s.OnKey((SessionKey)99);
            Assert.False(st.Handled);
            Assert.True(s.IsActive);
        }

        [Fact]
        public void ShiftTab_in_two_stops_toggles()
        {
            PlaceholderSession s = Start(2);
            Select(s.OnKey(SessionKey.ShiftTab), 1);
            Select(s.OnKey(SessionKey.ShiftTab), 0);
        }
    }
}
