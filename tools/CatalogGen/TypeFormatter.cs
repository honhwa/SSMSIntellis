using System.Globalization;

namespace SsmsIntelis.CatalogGen
{
    /// <summary>Formats a column/parameter type name with its arguments (builtin-catalog.md section 4).</summary>
    internal static class TypeFormatter
    {
        public static string Format(string typeName, int maxLength, int precision, int scale)
        {
            switch (typeName)
            {
                case "char":
                case "varchar":
                case "binary":
                case "varbinary":
                    return typeName + "(" + (maxLength == -1 ? "max" : maxLength.ToString(CultureInfo.InvariantCulture)) + ")";
                case "nchar":
                case "nvarchar":
                    return typeName + "(" + (maxLength == -1 ? "max" : (maxLength / 2).ToString(CultureInfo.InvariantCulture)) + ")";
                case "decimal":
                case "numeric":
                    return typeName + "(" + precision.ToString(CultureInfo.InvariantCulture) + "," + scale.ToString(CultureInfo.InvariantCulture) + ")";
                case "datetime2":
                case "time":
                case "datetimeoffset":
                    return typeName + "(" + scale.ToString(CultureInfo.InvariantCulture) + ")";
                default:
                    return typeName;
            }
        }
    }
}
