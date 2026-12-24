using System.Collections.Generic;
using System.Text;

namespace SsmsIntelis.Benchmarks
{
    /// <summary>Deterministic generator of a realistic T-SQL script (same output on net48 and net10.0).</summary>
    public static class ScriptGenerator
    {
        private static readonly string[] Tables =
        {
            "dbo.Orders", "dbo.OrderLines", "dbo.Customers", "dbo.Products", "dbo.Categories",
            "Sales.SalesPeople", "Sales.Regions", "hr.Employees", "dbo.Invoices", "dbo.Shipments",
        };

        private static readonly string[] Cols =
        {
            "Id", "Name", "Code", "CreatedDate", "Amount", "Status", "Total", "Quantity", "Price", "Description",
        };

        /// <summary>Generates a script of at least <paramref name="lines"/> lines (finishes the current statement).</summary>
        /// <param name="lines">Minimum line count.</param>
        /// <param name="seed">Seed; same seed gives identical output.</param>
        public static string Generate(int lines, int seed)
        {
            var g = new Gen(seed);
            var sb = new StringBuilder(lines * 48);
            int count = 0;
            int sinceGo = 0;
            sb.Append(":setvar DbName Sales\r\n:setvar Schema dbo\r\nUSE $(DbName);\r\nGO\r\n");
            count += 4;
            while (count < lines)
            {
                var stmt = new List<string>();
                g.Statement(stmt);
                foreach (string l in stmt) sb.Append(l).Append("\r\n");
                count += stmt.Count;
                sinceGo += stmt.Count;
                if (sinceGo >= 150)
                {
                    sb.Append("GO\r\n");
                    count++;
                    sinceGo = 0;
                }
            }

            return sb.ToString();
        }

        private sealed class Gen
        {
            private uint _s;
            private int _n;

            public Gen(int seed)
            {
                _s = (uint)seed * 2654435761u + 0x9E3779B9u;
                if (_s == 0) _s = 1;
            }

            private int Next(int max)
            {
                _s ^= _s << 13;
                _s ^= _s >> 17;
                _s ^= _s << 5;
                return (int)(_s % (uint)max);
            }

            private string T() => Tables[Next(Tables.Length)];

            private string C() => Cols[Next(Cols.Length)];

            public void Statement(List<string> o)
            {
                _n++;
                int r = Next(100);
                if (r < 40) Select(o);
                else if (r < 48) Declares(o);
                else if (r < 56) TempTable(o);
                else if (r < 64) Proc(o);
                else if (r < 70) Merge(o);
                else if (r < 78) Update(o);
                else if (r < 84) Delete(o);
                else if (r < 92) Comments(o);
                else Cte(o);
            }

            private void Select(List<string> o)
            {
                int kind = Next(4);
                int joins = 2 + Next(4);
                o.Add("-- report query " + _n);
                o.Add("SELECT TOP (" + (10 + Next(90)) + ")");
                o.Add("    a." + C() + " AS [Key], a." + C() + ", COUNT(*) AS Cnt,");
                o.Add("    SUM(a." + C() + ") OVER (PARTITION BY a." + C() + " ORDER BY a." + C() + ") AS RunningTotal,");
                o.Add("    ROW_NUMBER() OVER (ORDER BY a." + C() + " DESC) AS rn,");
                o.Add("    CASE WHEN a." + C() + " > 100 THEN 'high' WHEN a." + C() + " IS NULL THEN 'it''s null' ELSE 'low' END AS Bucket");
                o.Add("FROM " + T() + " AS a");
                for (int j = 0; j < joins; j++)
                {
                    string jt = Next(2) == 0 ? "INNER JOIN" : "LEFT JOIN";
                    o.Add("    " + jt + " " + T() + " AS j" + j + " ON j" + j + "." + C() + " = a." + C() + (Next(3) == 0 ? " AND j" + j + ".Status <> 'X'" : string.Empty));
                }

                if (kind == 0)
                {
                    o.Add("WHERE a." + C() + " IN (SELECT s." + C() + " FROM " + T() + " s WHERE s." + C() + " > @p" + Next(5) + ")");
                }
                else if (kind == 1)
                {
                    o.Add("WHERE EXISTS (SELECT 1 FROM " + T() + " e WHERE e." + C() + " = a." + C() + ")");
                }
                else
                {
                    o.Add("WHERE a." + C() + " BETWEEN '2020-01-01' AND '2024-12-31' /* range " + _n + " */");
                }

                o.Add("GROUP BY a." + C() + ", a." + C());
                o.Add("HAVING COUNT(*) > " + Next(10));
                o.Add("ORDER BY Cnt DESC, [Key];");
                o.Add(string.Empty);
            }

            private void Cte(List<string> o)
            {
                o.Add(";WITH base AS (");
                o.Add("    SELECT x." + C() + ", x." + C() + ", DENSE_RANK() OVER (PARTITION BY x." + C() + " ORDER BY x." + C() + ") AS dr");
                o.Add("    FROM " + T() + " x");
                o.Add("), agg AS (");
                o.Add("    SELECT b." + C() + ", MAX(b.dr) AS maxdr FROM base b GROUP BY b." + C());
                o.Add(")");
                o.Add("SELECT g.*, t." + C() + " FROM agg g JOIN " + T() + " t ON t." + C() + " = g." + C() + " WHERE g.maxdr > 1;");
                o.Add(string.Empty);
            }

            private void Declares(List<string> o)
            {
                o.Add("DECLARE @p0 INT = " + Next(1000) + ", @p1 NVARCHAR(50) = N'" + C() + " ''quoted''', @p2 DATETIME2 = SYSDATETIME();");
                o.Add("DECLARE @tbl TABLE (Id INT PRIMARY KEY, Name NVARCHAR(100), Amount DECIMAL(18, 2));");
                o.Add("SET @p0 = @p0 + $(Schema).fn" + Next(9) + "(@p1);");
                o.Add("IF @p0 > 10 PRINT 'big: ' + CAST(@p0 AS VARCHAR(10));");
                o.Add(string.Empty);
            }

            private void TempTable(List<string> o)
            {
                string n = "#tmp" + _n;
                o.Add("CREATE TABLE " + n + " (Id INT NOT NULL, Name NVARCHAR(100) NULL, Amount MONEY);");
                o.Add("INSERT INTO " + n + " (Id, Name, Amount) SELECT o." + C() + ", o." + C() + ", o." + C() + " FROM " + T() + " o;");
                o.Add("ALTER TABLE " + n + " ADD Flag BIT NOT NULL DEFAULT 0;");
                o.Add("SELECT t.Id, t.Name INTO #res" + _n + " FROM " + n + " t WHERE t.Amount > 0;");
                o.Add("DROP TABLE " + n + ";");
                o.Add(string.Empty);
            }

            private void Proc(List<string> o)
            {
                o.Add("CREATE OR ALTER PROCEDURE dbo.usp_Gen" + _n);
                o.Add("    @CustomerId INT,");
                o.Add("    @From DATE = NULL,");
                o.Add("    @Result INT OUTPUT");
                o.Add("AS");
                o.Add("BEGIN");
                o.Add("    SET NOCOUNT ON;");
                o.Add("    /* outer /* nested comment */ still comment */");
                o.Add("    BEGIN TRY");
                o.Add("        SELECT @Result = COUNT(*) FROM " + T() + " c WHERE c." + C() + " = @CustomerId AND c." + C() + " >= ISNULL(@From, '19000101');");
                o.Add("    END TRY");
                o.Add("    BEGIN CATCH");
                o.Add("        THROW;");
                o.Add("    END CATCH");
                o.Add("END;");
                o.Add("GO");
                o.Add(string.Empty);
            }

            private void Merge(List<string> o)
            {
                o.Add("MERGE " + T() + " AS tgt");
                o.Add("USING (SELECT s." + C() + ", s." + C() + " FROM " + T() + " s) AS src ON tgt." + C() + " = src." + C());
                o.Add("WHEN MATCHED THEN UPDATE SET tgt." + C() + " = src." + C());
                o.Add("WHEN NOT MATCHED BY TARGET THEN INSERT (" + C() + ", " + C() + ") VALUES (src." + C() + ", src." + C() + ")");
                o.Add("WHEN NOT MATCHED BY SOURCE THEN DELETE;");
                o.Add(string.Empty);
            }

            private void Update(List<string> o)
            {
                o.Add("UPDATE o SET o." + C() + " = o." + C() + " * 1.1, o." + C() + " = 'upd''d'");
                o.Add("FROM " + T() + " o INNER JOIN " + T() + " p ON p." + C() + " = o." + C());
                o.Add("WHERE p." + C() + " IS NOT NULL; -- line comment " + _n);
                o.Add(string.Empty);
            }

            private void Delete(List<string> o)
            {
                o.Add("DELETE d FROM " + T() + " d");
                o.Add("WHERE NOT EXISTS (SELECT 1 FROM " + T() + " k WHERE k." + C() + " = d." + C() + ");");
                o.Add(string.Empty);
            }

            private void Comments(List<string> o)
            {
                o.Add("-- ------------------------------------------------");
                o.Add("-- section " + _n + ": maintenance notes");
                o.Add("/* block comment " + _n);
                o.Add("   /* nested level 2 */");
                o.Add("   SELECT 'not code' -- ignored");
                o.Add("*/");
                o.Add("PRINT 'section " + _n + " done; it''s fine';");
                o.Add(string.Empty);
            }
        }
    }
}
