using System.Globalization;

namespace Gym.Infrastructure.Services;

/// <summary>What <see cref="AuditEntry.Action"/> says (H2).</summary>
public static class AuditActions
{
    public const string MemberDelete = "member.delete";
    public const string MemberRestore = "member.restore";

    /// <summary>A renewal that started on another day than the rule's (<see cref="RenewalStartDetail"/>).</summary>
    public const string RenewalStart = "member.renewal-start";
    public const string StaffDelete = "staff.delete";
    public const string StaffRestore = "staff.restore";
    public const string PositionPermissions = "permissions.position";
    public const string StaffPermissions = "permissions.staff";

    /// <summary>v0.8: "Reset data" (the entity id is the backup taken just before it).</summary>
    public const string DataReset = "data.reset";

    /// <summary>A1: a month closed or opened again (the entity id is <c>yyyy-MM</c>), an expense deleted.</summary>
    public const string MonthClosed = "month.close";
    public const string MonthReopened = "month.reopen";
    public const string ExpenseDelete = "expense.delete";

    /// <summary>A paid payroll cancelled (the entity id is <c>yyyy-MM</c>).</summary>
    public const string PayrollCancel = "payroll.cancel";

    /// <summary>v0.9, the messages: settings (never the password), a template, an automatic message, a sending, a file of numbers…</summary>
    public const string MessageSettings = "messages.settings";
    public const string MessageCertificate = "messages.certificate";
    public const string MessageTemplate = "messages.template";
    public const string MessageTemplateDelete = "messages.template-delete";
    public const string MessageRule = "messages.rule";
    public const string MessageSend = "messages.send";
    public const string MessageResend = "messages.resend";
    public const string MessageCancel = "messages.cancel";
    public const string MessageNumbers = "messages.numbers";
}

/// <summary>What <see cref="AuditEntry.Entity"/> says (H2).</summary>
public static class AuditEntities
{
    public const string Member = "member";
    public const string Staff = "staff";
    public const string Position = "position";

    /// <summary>v0.8: the whole database ("Reset data").</summary>
    public const string Database = "database";

    /// <summary>A1.</summary>
    public const string Month = "month";
    public const string Expense = "expense";
    public const string Payroll = "payroll";

    /// <summary>v0.9.</summary>
    public const string Messages = "messages";
}

/// <summary>The detail of <see cref="AuditActions.RenewalStart"/>: <c>start=2026-12-28;rule=2026-12-21;days=3</c>.</summary>
public static class RenewalStartDetail
{
    public static string Write(RenewalStartChangeDto change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return string.Create(CultureInfo.InvariantCulture, $"start={change.Start:yyyy-MM-dd};rule={change.Rule:yyyy-MM-dd};days={change.UnpaidDays}");
    }

    /// <summary>Null for a text of another form.</summary>
    public static RenewalStartChangeDto? Read(string? detail)
    {
        var parts = (detail ?? "").Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);
        return Day("start") is { } start && Day("rule") is { } rule && int.TryParse(parts.GetValueOrDefault("days"), CultureInfo.InvariantCulture, out var days)
            ? new RenewalStartChangeDto(start, rule, days)
            : null;

        DateOnly? Day(string key) =>
            DateOnly.TryParseExact(parts.GetValueOrDefault(key), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;
    }
}

/// <summary>The audit log (H2): deletes, restores and permission changes, with who, when, where and a note. Server only.</summary>
public sealed class AuditService(GymDbContext db)
{
    /// <summary>Adds an entry to the context (saved with the change it records). Nothing on a station's database.</summary>
    public static void Add(
        GymDbContext db, DateTime at, int? staffId, string action, string entity, string entityId, string? station, string? note, string? detail = null)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (db.Scope != ModelScope.Server)
        {
            return;
        }

        db.AuditLog.Add(new AuditEntry
        {
            At = at,
            StaffId = staffId,
            Action = action,
            Entity = entity,
            EntityId = entityId,
            Station = Cut(station, AuditEntry.StationMaxLength),
            Note = Cut(note, AuditEntry.NoteMaxLength),
            Detail = Cut(detail, AuditEntry.DetailMaxLength),
        });
    }

    /// <summary>The entries over UTC times (newest first), optionally of one entity.</summary>
    public async Task<IReadOnlyList<AuditEntryDto>> ListAsync(DateTime? from, DateTime? to, string? entity, string? entityId, CancellationToken ct = default)
    {
        var query = db.AuditLog.AsNoTracking();
        if (from is { } start)
        {
            var utc = ToUtc(start);
            query = query.Where(a => a.At >= utc);
        }

        if (to is { } end)
        {
            var utc = ToUtc(end);
            query = query.Where(a => a.At <= utc);
        }

        if (!string.IsNullOrWhiteSpace(entity))
        {
            query = query.Where(a => a.Entity == entity);
        }

        if (!string.IsNullOrWhiteSpace(entityId))
        {
            query = query.Where(a => a.EntityId == entityId);
        }

        var rows = await query.OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(1000).ToListAsync(ct);
        var ids = rows.Where(r => r.StaffId is not null).Select(r => r.StaffId!.Value).Distinct().ToList();
        var names = await db.Staff.AsNoTracking().Where(s => ids.Contains(s.Id)).ToDictionaryAsync(s => s.Id, s => s.FullName, ct);
        return rows
            .Select(r => new AuditEntryDto(r.Id, r.At, r.StaffId, r.StaffId is { } by ? names.GetValueOrDefault(by) : null, r.Action, r.Entity, r.EntityId, r.Station, r.Note, r.Detail))
            .ToList();
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        _ => value,
    };

    private static string? Cut(string? value, int max) => value is { Length: > 0 } text ? (text.Length > max ? text[..max] : text) : null;
}
