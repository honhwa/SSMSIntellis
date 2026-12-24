using System.Linq;
using SsmsIntelis.Host.Options;
using Xunit;

namespace SsmsIntelis.Host.Tests.Keys
{
    /// <summary>D-027: chord conflicts and the chord-free list (M3/M4: PasteParameterTip, File.OpenFolder).</summary>
    public class ChordsTests
    {
        [Theory]
        [InlineData("Shift+Ctrl+Alt+P", "CTRL+SHIFT+ALT+P")]
        [InlineData("ctrl+k, ctrl+q", "CTRL+K, CTRL+Q")]
        [InlineData("Alt+Ctrl+D", "CTRL+ALT+D")]
        public void Normalize_orders_modifiers(string keys, string expected) => Assert.Equal(expected, Chords.Normalize(keys));

        [Theory]
        [InlineData("Text Editor::Ctrl+Shift+Alt+P", "Ctrl+Shift+Alt+P", true)]
        [InlineData("Global::Shift+Ctrl+Alt+O", "Ctrl+Shift+Alt+O", true)]
        [InlineData("Global::Ctrl+K, Ctrl+Q", "Ctrl+K, Ctrl+Q", true)]
        [InlineData("Global::Ctrl+K, Ctrl+C", "Ctrl+K, Ctrl+Q", false)]
        [InlineData("Global::Ctrl+K", "Ctrl+K, Ctrl+Q", true)]          // the prefix fires on its own
        [InlineData("Global::Ctrl+Q", "Ctrl+Q, Ctrl+I", true)]
        [InlineData("Text Editor::Ctrl+Alt+D, Ctrl+X", "Ctrl+Alt+D", true)] // our single stroke is someone's prefix
        [InlineData("Solution Explorer::Ctrl+K", "Ctrl+K, Ctrl+Q", false)]
        [InlineData("Solution Explorer::Ctrl+K, Ctrl+Q", "Ctrl+K, Ctrl+Q", true)] // same keys are always reported
        public void Blocks_table(string binding, string chord, bool expected) => Assert.Equal(expected, Chords.Blocks(binding, chord));

        [Fact]
        public void Free_excludes_used_chords_prefix_singles_and_ignores_other_scopes()
        {
            var bindings = new[]
            {
                "Text Editor::Ctrl+Shift+Alt+P", "Global::Ctrl+Shift+Alt+O", "Global::Ctrl+K, Ctrl+C", "Global::Ctrl+Q",
                "Global::Ctrl+Alt+D, Ctrl+X", "Solution Explorer::Ctrl+Shift+Alt+Z", "Global::Ctrl+Alt+P",
            };
            var free = Chords.Free(bindings, Chords.Candidates());
            Assert.DoesNotContain("Ctrl+Shift+Alt+P", free);
            Assert.DoesNotContain("Ctrl+Shift+Alt+O", free);
            Assert.DoesNotContain("Ctrl+K, Ctrl+C", free);
            Assert.DoesNotContain("Ctrl+Alt+D", free);
            Assert.DoesNotContain("Ctrl+Alt+P", free);
            Assert.DoesNotContain(free, c => c.StartsWith("Ctrl+Q,"));
            Assert.Contains("Ctrl+Shift+Alt+D", free);
            Assert.Contains("Ctrl+Shift+Alt+Z", free);
            Assert.Contains("Ctrl+K, Ctrl+Q", free);
        }

        [Fact]
        public void Candidates_cover_the_requested_families()
        {
            var all = Chords.Candidates().ToList();
            Assert.Equal(36 + 26 + 3 * 26, all.Count);
            Assert.Contains("Ctrl+K, Ctrl+I", all);
            Assert.Contains("Ctrl+Q, Ctrl+I", all);
            Assert.Contains("Ctrl+Shift+Alt+9", all);
        }

        [Fact]
        public void User_shortcuts_are_read_back_to_back_and_removals_marked()
        {
            const string xml = "<UserSettings><Category><KeyboardShortcuts><ShortcutsScheme/><UserShortcuts>" +
                "<RemoveShortcut Command=\"Window.QuickLaunch\" Scope=\"Global\">Ctrl+Shift+P</RemoveShortcut>" +
                "<Shortcut Command=\"Microsoft.SqlServer.Management.SqlFormatter.FormatSqlCommand\" Scope=\"Global\">Ctrl+K, Ctrl+Q</Shortcut>" +
                "<Shortcut Command=\"X.Empty\" Scope=\"Global\"/>" +
                "<Shortcut Command=\"Edit.CharTranspose\" Scope=\"Text Editor\">Ctrl+T</Shortcut>" +
                "</UserShortcuts><DefaultShortcuts><Shortcut Command=\"View.ViewCode\" Scope=\"Global\">F7</Shortcut></DefaultShortcuts>" +
                "</KeyboardShortcuts></Category></UserSettings>";
            var list = Chords.UserShortcuts(xml);
            Assert.Equal(new[]
            {
                "-Window.QuickLaunch=Global::Ctrl+Shift+P",
                "Microsoft.SqlServer.Management.SqlFormatter.FormatSqlCommand=Global::Ctrl+K, Ctrl+Q",
                "Edit.CharTranspose=Text Editor::Ctrl+T",
            }, list.Select(kv => kv.Key + "=" + kv.Value).ToArray());
            Assert.True(Chords.Blocks(list[1].Value, "Ctrl+K, Ctrl+Q"));
            Assert.DoesNotContain("Ctrl+K, Ctrl+Q", Chords.Free(list.Select(kv => kv.Value), Chords.Candidates()));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("<UserShortcuts><Shortcut Command=\"a\" Scope=\"Global\">Ctrl+A</Shortcut>")] // truncated
        public void User_shortcuts_tolerate_bad_input(string xml) => Assert.True(Chords.UserShortcuts(xml).Count <= 1);
    }
}
