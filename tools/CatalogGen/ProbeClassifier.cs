using System;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Builds probe batches and classifies their outcome (builtin-catalog.md section 4). No server needed.</summary>
    internal static class ProbeClassifier
    {
        /// <summary>The batch text for one probe. The name must be a plain identifier.</summary>
        public static string BuildBatch(ProbeKind kind, string name)
        {
            if (!IsIdentifier(name))
            {
                throw new ArgumentException("Not a plain identifier: " + name, nameof(name));
            }

            switch (kind)
            {
                case ProbeKind.Rowset: return "SET NOEXEC ON; SELECT * FROM " + name + "();";
                case ProbeKind.NoParens: return "SET NOEXEC ON; SELECT " + name + ";";
                default: return "SET NOEXEC ON; SELECT " + name + "();";
            }
        }

        /// <summary>Classifies a probe. errorNumber is null when the batch compiled without error.</summary>
        public static ProbeResult Classify(ProbeKind kind, int? errorNumber)
        {
            if (errorNumber == null)
            {
                return new ProbeResult(true, false);
            }

            int n = errorNumber.Value;
            bool absent;
            switch (kind)
            {
                case ProbeKind.Rowset: absent = n == 208 || n == 195; break;
                case ProbeKind.NoParens: absent = n == 207; break;
                default: absent = n == 195; break;
            }

            if (absent)
            {
                return new ProbeResult(false, false);
            }

            return new ProbeResult(true, n == 102 || n == 156);
        }

        public static bool IsIdentifier(string name)
        {
            if (name.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < name.Length; i++)
            {
                char c = name[i];
                bool ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '_' || (i > 0 && c >= '0' && c <= '9');
                if (!ok)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
