namespace SsmsIntelis.Core.Statements
{
    /// <summary>Kind of a statement found by <see cref="StatementIndex"/>.</summary>
    public enum StatementKind : byte
    {
        /// <summary>Unrecognized construct or SQLCMD command.</summary>
        Unknown,
        /// <summary>Select statement.</summary>
        Select,
        /// <summary>Insert statement.</summary>
        Insert,
        /// <summary>Update statement.</summary>
        Update,
        /// <summary>Delete statement.</summary>
        Delete,
        /// <summary>Merge statement.</summary>
        Merge,
        /// <summary>WITH (common table expression head and its DML body).</summary>
        With,
        /// <summary>Declare statement.</summary>
        Declare,
        /// <summary>Set statement.</summary>
        Set,
        /// <summary>If statement.</summary>
        If,
        /// <summary>Else statement.</summary>
        Else,
        /// <summary>While statement.</summary>
        While,
        /// <summary>Begin statement.</summary>
        Begin,
        /// <summary>End statement.</summary>
        End,
        /// <summary>BeginTry statement.</summary>
        BeginTry,
        /// <summary>EndTry statement.</summary>
        EndTry,
        /// <summary>BeginCatch statement.</summary>
        BeginCatch,
        /// <summary>EndCatch statement.</summary>
        EndCatch,
        /// <summary>BeginTran statement.</summary>
        BeginTran,
        /// <summary>Commit statement.</summary>
        Commit,
        /// <summary>Rollback statement.</summary>
        Rollback,
        /// <summary>Save statement.</summary>
        Save,
        /// <summary>Exec statement.</summary>
        Exec,
        /// <summary>Create statement.</summary>
        Create,
        /// <summary>Alter statement.</summary>
        Alter,
        /// <summary>Drop statement.</summary>
        Drop,
        /// <summary>Truncate statement.</summary>
        Truncate,
        /// <summary>Use statement.</summary>
        Use,
        /// <summary>Print statement.</summary>
        Print,
        /// <summary>Return statement.</summary>
        Return,
        /// <summary>Throw statement.</summary>
        Throw,
        /// <summary>Raiserror statement.</summary>
        Raiserror,
        /// <summary>Break statement.</summary>
        Break,
        /// <summary>Continue statement.</summary>
        Continue,
        /// <summary>Goto statement.</summary>
        Goto,
        /// <summary>Waitfor statement.</summary>
        Waitfor,
        /// <summary>Grant statement.</summary>
        Grant,
        /// <summary>Deny statement.</summary>
        Deny,
        /// <summary>Revoke statement.</summary>
        Revoke,
        /// <summary>Open statement.</summary>
        Open,
        /// <summary>Close statement.</summary>
        Close,
        /// <summary>Fetch statement.</summary>
        Fetch,
        /// <summary>Deallocate statement.</summary>
        Deallocate,
        /// <summary>Dbcc statement.</summary>
        Dbcc,
        /// <summary>Backup statement.</summary>
        Backup,
        /// <summary>Restore statement.</summary>
        Restore,
        /// <summary>Bulk statement.</summary>
        Bulk,
        /// <summary>Kill statement.</summary>
        Kill,
        /// <summary>Checkpoint statement.</summary>
        Checkpoint,
        /// <summary>Reconfigure statement.</summary>
        Reconfigure,
        /// <summary>Shutdown statement.</summary>
        Shutdown,
        /// <summary>CREATE or ALTER of a procedure, function, trigger or view up to and including AS.</summary>
        ModuleHeader,
        /// <summary>No tokens (caret in a fresh statement) or a comment-only batch.</summary>
        Empty,
    }
}
