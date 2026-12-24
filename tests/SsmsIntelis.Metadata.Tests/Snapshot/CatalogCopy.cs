using SsmsIntelis.Core.Catalog;
using SsmsIntelis.Metadata.Snapshot;

namespace SsmsIntelis.Metadata.Tests.Snapshot
{
    internal static class CatalogCopy
    {
        /// <summary>Feeds any catalog through <see cref="SnapshotBuilder"/>.</summary>
        public static SchemaSnapshot ToSnapshot(ISchemaCatalog src)
        {
            var b = new SnapshotBuilder(src.DatabaseName);
            b.SetDefaultSchema(src.DefaultSchema);
            foreach (var d in src.Databases) b.AddDatabase(d);
            foreach (var s in src.Schemas) b.AddSchema(s);
            foreach (var o in src.Objects)
            {
                b.AddObject(o.Id, o.Schema, o.Name, o.Kind, o.SynonymTargetId, null, o.ParentName);
                if (o.Kind == ObjectKinds.Synonym) continue;
                foreach (var c in src.GetColumns(o.Id)) b.AddColumn(o.Id, c.Name, c.TypeName, c.Ordinal, c.Flags);
                foreach (var p in src.GetParameters(o.Id)) b.AddParameter(o.Id, p.Name, p.TypeName, p.Ordinal, p.IsOutput, p.HasDefault);
                foreach (var fk in src.GetForeignKeys(o.Id))
                    if (fk.FromObjectId == o.Id) b.AddForeignKey(fk.Name, fk.FromObjectId, fk.FromColumns, fk.ToObjectId, fk.ToColumns);
            }
            return b.Build();
        }

        public static void AssertEqual(ISchemaCatalog a, ISchemaCatalog b)
        {
            Xunit.Assert.Equal(a.DatabaseName, b.DatabaseName);
            Xunit.Assert.Equal(a.DefaultSchema, b.DefaultSchema);
            Xunit.Assert.Equal((System.Collections.Generic.IEnumerable<string>)a.Databases, b.Databases);
            Xunit.Assert.Equal((System.Collections.Generic.IEnumerable<string>)a.Schemas, b.Schemas);
            Xunit.Assert.Equal(a.Objects.Count, b.Objects.Count);
            for (int i = 0; i < a.Objects.Count; i++)
            {
                var x = a.Objects[i]; var y = b.Objects[i];
                Xunit.Assert.Equal((x.Id, x.Schema, x.Name, x.Kind, x.SynonymTargetId, x.ParentName), (y.Id, y.Schema, y.Name, y.Kind, y.SynonymTargetId, y.ParentName));
                var xc = a.GetColumns(x.Id); var yc = b.GetColumns(x.Id);
                Xunit.Assert.Equal(xc.Count, yc.Count);
                for (int k = 0; k < xc.Count; k++)
                    Xunit.Assert.Equal((xc[k].Name, xc[k].TypeName, xc[k].Ordinal, xc[k].Flags), (yc[k].Name, yc[k].TypeName, yc[k].Ordinal, yc[k].Flags));
                var xp = a.GetParameters(x.Id); var yp = b.GetParameters(x.Id);
                Xunit.Assert.Equal(xp.Count, yp.Count);
                for (int k = 0; k < xp.Count; k++)
                    Xunit.Assert.Equal((xp[k].Name, xp[k].TypeName, xp[k].Ordinal, xp[k].IsOutput, xp[k].HasDefault), (yp[k].Name, yp[k].TypeName, yp[k].Ordinal, yp[k].IsOutput, yp[k].HasDefault));
                var xf = a.GetForeignKeys(x.Id); var yf = b.GetForeignKeys(x.Id);
                Xunit.Assert.Equal(xf.Count, yf.Count);
                for (int k = 0; k < xf.Count; k++)
                {
                    Xunit.Assert.Equal((xf[k].Name, xf[k].FromObjectId, xf[k].ToObjectId), (yf[k].Name, yf[k].FromObjectId, yf[k].ToObjectId));
                    Xunit.Assert.Equal((System.Collections.Generic.IEnumerable<string>)xf[k].FromColumns, yf[k].FromColumns);
                    Xunit.Assert.Equal((System.Collections.Generic.IEnumerable<string>)xf[k].ToColumns, yf[k].ToColumns);
                }
            }
        }
    }
}
