namespace Gym.Domain;

// Permissions per position and per staff member, and the audit log (H2, docs/PLAN.md "Dynamic staff, lists and network
// (H2)"). The names are the catalog's (Gym.Contracts PermissionNames).

/// <summary>A permission a position has (one row per name). Synced to both station scopes.</summary>
public class PositionPermission
{
    public const int NameMaxLength = 64;

    public int Id { get; set; }

    public int PositionId { get; set; }

    public string Name { get; set; } = "";

    public int? GrantedById { get; set; }

    public DateTime GrantedAt { get; set; }
}

/// <summary>A staff member's own override of a permission: granted (added) or denied (taken off his position's set). Synced.</summary>
public class StaffPermission
{
    public int Id { get; set; }

    public int StaffId { get; set; }

    public string Name { get; set; } = "";

    public bool Granted { get; set; }

    public int? SetById { get; set; }

    public DateTime SetAt { get; set; }
}

/// <summary>One audited action (a delete, a restore, a permission change). Server only.</summary>
public class AuditEntry
{
    public const int ActionMaxLength = 48;
    public const int EntityMaxLength = 32;
    public const int EntityIdMaxLength = 64;
    public const int StationMaxLength = 64;
    public const int NoteMaxLength = 300;
    public const int DetailMaxLength = 4000;

    public long Id { get; set; }

    public DateTime At { get; set; }

    /// <summary>Who did it (null: the system).</summary>
    public int? StaffId { get; set; }

    /// <summary>What was done (<c>AuditActions</c>).</summary>
    public string Action { get; set; } = "";

    /// <summary>On what: <c>member</c>, <c>staff</c> or <c>position</c>.</summary>
    public string Entity { get; set; } = "";

    public string EntityId { get; set; } = "";

    /// <summary>The station it came from (an operation made on a PC), or null (the server / Admin app).</summary>
    public string? Station { get; set; }

    public string? Note { get; set; }

    /// <summary>Details (e.g. the permission names before and after).</summary>
    public string? Detail { get; set; }
}
