using System.Reflection;
using Xunit;

namespace SsmsIntelis.Host.Tests
{
    public class PlaceholderTests
    {
        [Fact]
        public void Host_assembly_loads()
        {
            Assembly host = Assembly.Load("SsmsIntelis.Host");
            Assert.Equal("SsmsIntelis.Host", host.GetName().Name);
        }
    }
}
