using System;

namespace SsmsIntelis.Metadata.Snapshot
{
    /// <summary>Cheap fingerprint of a loaded catalog, compared by the refresh logic (META-004).</summary>
    public readonly struct ChangeStamp : IEquatable<ChangeStamp>
    {
        /// <summary>Creates a stamp.</summary>
        public ChangeStamp(long maxModifyDateTicks, int objectCount, int columnCount)
        {
            MaxModifyDateTicks = maxModifyDateTicks;
            ObjectCount = objectCount;
            ColumnCount = columnCount;
        }

        /// <summary>Latest object modify date in <see cref="DateTime.Ticks"/> (0 when unknown).</summary>
        public long MaxModifyDateTicks { get; }

        /// <summary>Number of objects.</summary>
        public int ObjectCount { get; }

        /// <summary>Number of columns.</summary>
        public int ColumnCount { get; }

        /// <summary>Latest modify date, or <see cref="DateTime.MinValue"/>.</summary>
        public DateTime MaxModifyDate => new DateTime(MaxModifyDateTicks, DateTimeKind.Utc);

        /// <inheritdoc />
        public bool Equals(ChangeStamp other) =>
            MaxModifyDateTicks == other.MaxModifyDateTicks && ObjectCount == other.ObjectCount && ColumnCount == other.ColumnCount;

        /// <inheritdoc />
        public override bool Equals(object? obj) => obj is ChangeStamp s && Equals(s);

        /// <inheritdoc />
        public override int GetHashCode() => unchecked((MaxModifyDateTicks.GetHashCode() * 31 + ObjectCount) * 31 + ColumnCount);
    }
}
