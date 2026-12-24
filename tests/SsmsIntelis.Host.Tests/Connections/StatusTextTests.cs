using SsmsIntelis.Host.Connections;
using SsmsIntelis.Host.Options;
using Xunit;

namespace SsmsIntelis.Host.Tests.Connections
{
    public class StatusTextTests
    {
        [Fact]
        public void Texts()
        {
            Assert.Equal("SSMSIntellis: ready (12 objects)", StatusText.For(ConnectionStatus.Ready(12), true));
            Assert.Equal("SSMSIntellis: loading\u2026", StatusText.For(ConnectionStatus.Loading, true));
            Assert.Equal("SSMSIntellis: script-only \u2013 filtered", StatusText.For(ConnectionStatus.ScriptLocal("filtered"), true));
            Assert.Equal("SSMSIntellis: script-only \u2013 login failed", StatusText.For(ConnectionStatus.Failed("login failed"), true));
            Assert.Equal("SSMSIntellis: not connected", StatusText.For(ConnectionStatus.NotConnected, true));
            Assert.Equal("SSMSIntellis: not connected", StatusText.For(null, true));
        }

        [Fact]
        public void Disabled_is_off_whatever_the_status()
        {
            Assert.Equal("SSMSIntellis: off", StatusText.For(ConnectionStatus.Ready(3), false));
            Assert.Equal("SSMSIntellis: off", StatusText.For(null, false));
        }

        [Fact]
        public void WithEnabled_keeps_everything_else()
        {
            var o = new IntelisOptions(enabled: true, autoShowDelayMs: 100, commitKeys: CommitKeys.Tab, commitOnSpace: true, maxItems: 42,
                serverInclude: "a", serverExclude: "b", databaseInclude: "c", databaseExclude: "d", fileLog: true);
            var off = o.WithEnabled(false);
            Assert.False(off.Enabled);
            Assert.Equal(100, off.AutoShowDelayMs); Assert.Equal(CommitKeys.Tab, off.CommitKeys); Assert.True(off.CommitOnSpace);
            Assert.Equal(42, off.MaxItems); Assert.Equal("a", off.ServerInclude); Assert.Equal("b", off.ServerExclude);
            Assert.Equal("c", off.DatabaseInclude); Assert.Equal("d", off.DatabaseExclude); Assert.True(off.FileLog);
            Assert.True(off.WithEnabled(true).Enabled);
        }
    }
}
