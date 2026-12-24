using System;
using System.Globalization;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Formats catalog type names in the D-020 lower-case format, e.g. nvarchar(max), decimal(10,2).</summary>
    public static class TypeNames
    {
        /// <summary>Formats a type from sys.types name and sys.columns max_length/precision/scale.</summary>
        /// <param name="typeName">Base type name.</param>
        /// <param name="maxLengthBytes">max_length in bytes (-1 = max).</param>
        /// <param name="precision">Precision.</param>
        /// <param name="scale">Scale.</param>
        public static string Format(string typeName, int maxLengthBytes, int precision, int scale)
        {
            string t = (typeName ?? string.Empty).ToLowerInvariant();
            switch (t)
            {
                case "char":
                case "varchar":
                case "binary":
                case "varbinary":
                    return t + (maxLengthBytes < 0 ? "(max)" : "(" + maxLengthBytes.ToString(CultureInfo.InvariantCulture) + ")");
                case "nchar":
                case "nvarchar":
                    return t + (maxLengthBytes < 0 ? "(max)" : "(" + (maxLengthBytes / 2).ToString(CultureInfo.InvariantCulture) + ")");
                case "decimal":
                case "numeric":
                    return t + "(" + precision.ToString(CultureInfo.InvariantCulture) + "," + scale.ToString(CultureInfo.InvariantCulture) + ")";
                case "datetime2":
                case "datetimeoffset":
                case "time":
                    return t + "(" + scale.ToString(CultureInfo.InvariantCulture) + ")";
                default:
                    return t;
            }
        }
    }
}
