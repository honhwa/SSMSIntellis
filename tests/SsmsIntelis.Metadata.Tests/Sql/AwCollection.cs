using Xunit;

namespace SsmsIntelis.Metadata.Tests
{
    /// <summary>
    /// Tests that create objects in IntelisMeta_Aw, or compare its counts or change stamp, run one at a time:
    /// a procedure created by one test changes the stamp and counts another test reads.
    /// </summary>
    [CollectionDefinition(Name)]
    public sealed class AwCollection
    {
        public const string Name = "IntelisMeta_Aw";
    }
}
