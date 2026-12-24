using System;

namespace SsmsIntelis.Metadata.Service
{
    /// <summary>Identity of a metadata snapshot: server, database and principal (login name or <c>windows:DOMAIN\user</c>). Never holds secrets.</summary>
    public sealed class ConnectionKey : IEquatable<ConnectionKey>
    {
        private readonly int _hash;

        /// <summary>Creates a key; null parts become empty. An empty database is valid (it arrives later).</summary>
        public ConnectionKey(string? server, string? database, string? principal)
        {
            Server = server ?? string.Empty;
            Database = database ?? string.Empty;
            Principal = principal ?? string.Empty;
            var c = StringComparer.OrdinalIgnoreCase;
            unchecked { _hash = (c.GetHashCode(Server) * 31 + c.GetHashCode(Database)) * 31 + c.GetHashCode(Principal); }
        }

        /// <summary>Server name.</summary>
        public string Server { get; }

        /// <summary>Database name, possibly empty.</summary>
        public string Database { get; }

        /// <summary>Login name or <c>windows:DOMAIN\user</c>.</summary>
        public string Principal { get; }

        /// <inheritdoc />
        public bool Equals(ConnectionKey? other) =>
            other != null && _hash == other._hash
            && string.Equals(Server, other.Server, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Database, other.Database, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Principal, other.Principal, StringComparison.OrdinalIgnoreCase);

        /// <inheritdoc />
        public override bool Equals(object? obj) => Equals(obj as ConnectionKey);

        /// <inheritdoc />
        public override int GetHashCode() => _hash;

        /// <inheritdoc />
        public override string ToString() => Server + "/" + Database + " (" + Principal + ")";
    }
}
