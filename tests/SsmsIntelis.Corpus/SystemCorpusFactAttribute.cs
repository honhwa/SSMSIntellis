using Xunit;

namespace SsmsIntelis.Corpus
{
    /// <summary>A fact that is skipped (with a message) when artifacts/corpus does not exist.</summary>
    internal sealed class SystemCorpusFactAttribute : FactAttribute
    {
        public SystemCorpusFactAttribute()
        {
            if (CorpusFiles.SystemCorpusDir() == null) Skip = CorpusFiles.SystemCorpusMissing;
        }
    }
}
