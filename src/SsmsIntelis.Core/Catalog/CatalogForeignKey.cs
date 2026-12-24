using System;
using System.Collections.Generic;

namespace SsmsIntelis.Core.Catalog
{
    /// <summary>A foreign key relationship.</summary>
    public sealed class CatalogForeignKey
    {
        /// <summary>Creates a foreign key entry.</summary>
        /// <param name="name">Constraint name.</param>
        /// <param name="fromObjectId">Referencing object id.</param>
        /// <param name="toObjectId">Referenced object id.</param>
        /// <param name="fromColumns">Referencing columns.</param>
        /// <param name="toColumns">Referenced columns.</param>
        public CatalogForeignKey(string name, int fromObjectId, int toObjectId, IReadOnlyList<string> fromColumns, IReadOnlyList<string> toColumns)
        {
            Name = name;
            FromObjectId = fromObjectId;
            ToObjectId = toObjectId;
            FromColumns = fromColumns ?? throw new ArgumentNullException(nameof(fromColumns));
            ToColumns = toColumns ?? throw new ArgumentNullException(nameof(toColumns));
        }

        /// <summary>Constraint name.</summary>
        public string Name { get; }

        /// <summary>Referencing object id.</summary>
        public int FromObjectId { get; }

        /// <summary>Referenced object id.</summary>
        public int ToObjectId { get; }

        /// <summary>Referencing columns.</summary>
        public IReadOnlyList<string> FromColumns { get; }

        /// <summary>Referenced columns.</summary>
        public IReadOnlyList<string> ToColumns { get; }
    }
}
