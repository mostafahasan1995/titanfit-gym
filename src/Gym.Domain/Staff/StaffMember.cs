namespace Gym.Domain;

/// <summary>The job of a staff member.</summary>
public enum StaffType
{
    Admin = 0,
    Reception = 1,
    Cashier = 2,

    /// <summary>A gym employee who trains members. Usually has no login. Rated monthly by management.</summary>
    ClubTrainer = 3,

    /// <summary>Any other job (cleaning, bar, chef, barista, waiter, supervisor): the position says which (H1).</summary>
    Other = 4,
}

/// <summary>
/// The login's role. Since H2 only <see cref="Admin"/> means something: a full administrator (everything; every login of
/// the built-in Administrator position gets it). Reception and Cashier are labels kept for older data; what a login may do
/// comes from his position's permissions and his overrides (docs/PLAN.md "Dynamic staff, lists and network (H2)").
/// </summary>
public enum StaffRole
{
    Admin = 0,
    Reception = 1,
    Cashier = 2,
}

/// <summary>A gym employee. The login (username, password) is optional.</summary>
public class StaffMember
{
    public const int NameMaxLength = 100;
    public const int UsernameMinLength = 3;
    public const int UsernameMaxLength = 32;
    public const int PasswordMinLength = 6;
    public const int PasswordMaxLength = 128;
    public const int DeleteNoteMaxLength = 300;
    public const int PhotoFileMaxLength = 200;

    public int Id { get; set; }

    public string FullName { get; set; } = "";

    public string? Phone { get; set; }

    public StaffType Type { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Lower case. Null when the staff member has no login.</summary>
    public string? Username { get; set; }

    public string? PasswordHash { get; set; }

    public StaffRole? Role { get; set; }

    /// <summary>Changes when the password, role, username or active flag changes; older tokens stop working.</summary>
    public Guid SecurityStamp { get; set; } = Guid.NewGuid();

    public DateTime CreatedAt { get; set; }

    public DateTime? LastLoginAt { get; set; }

    /// <summary>His position (job, H1); its staff type is his <see cref="Type"/>.</summary>
    public int? PositionId { get; set; }

    /// <summary>His fixed weekly shift (H1).</summary>
    public int? ShiftId { get; set; }

    /// <summary>His weekly day off (H1).</summary>
    public DayOfWeek? DayOff { get; set; }

    /// <summary>First day of employment (H1); null: before any payroll.</summary>
    public DateOnly? HiredOn { get; set; }

    /// <summary>Last day of employment (dismissal or leaving, H1).</summary>
    public DateOnly? EndedOn { get; set; }

    /// <summary>Deleted (H2, soft): hidden from the lists, login refused, kiosk scans not recorded; history kept.</summary>
    public DateTime? DeletedAt { get; set; }

    public int? DeletedById { get; set; }

    public string? DeleteNote { get; set; }

    public bool IsDeleted => DeletedAt is not null;

    /// <summary>
    /// v0.8: file name of his photo in the server's photo folder (webcam or file, JPEG or PNG up to 5 MB, like the members'),
    /// or null. Synced to the stations; a Reception PC keeps the bytes for the attendance kiosk card (also offline).
    /// </summary>
    public string? PhotoFile { get; set; }

    /// <summary>A username is the login (H2: the role is optional; the permissions say what it may do).</summary>
    public bool HasLogin => Username is not null;

    public bool CanLogIn => IsActive && !IsDeleted && HasLogin && PasswordHash is not null;

    public bool IsActiveAdmin => CanLogIn && Role == StaffRole.Admin;

    /// <summary>The role a login gets when none is chosen: the same as the job. Club trainers need an explicit role.</summary>
    public static StaffRole? DefaultRoleFor(StaffType type) => type switch
    {
        StaffType.Admin => StaffRole.Admin,
        StaffType.Reception => StaffRole.Reception,
        StaffType.Cashier => StaffRole.Cashier,
        _ => null,
    };

    /// <summary>Trims and lower-cases; returns null for an empty value.</summary>
    public static string? NormalizeUsername(string? username) =>
        string.IsNullOrWhiteSpace(username) ? null : username.Trim().ToLowerInvariant();

    /// <summary>3 to 32 characters: a-z, 0-9, '.', '_' or '-'.</summary>
    public static bool IsValidUsername(string? normalized) =>
        normalized is { Length: >= UsernameMinLength and <= UsernameMaxLength }
        && normalized.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '.' or '_' or '-');

    public static void EnsureValidPassword(string? password)
    {
        if (password is null || password.Length < PasswordMinLength || password.Length > PasswordMaxLength)
        {
            throw new DomainException(
                "invalid_password",
                $"The password must be {PasswordMinLength} to {PasswordMaxLength} characters long.");
        }
    }

    public void RotateSecurityStamp() => SecurityStamp = Guid.NewGuid();

    /// <summary>
    /// H2: every login of the built-in Administrator position is a full administrator (role Admin); one who leaves it gets
    /// the default role of his new type (null for a club trainer or another job). His old tokens stop working.
    /// </summary>
    public void SyncRoleWithPosition(bool inAdministrator, bool wasInAdministrator)
    {
        if (!HasLogin)
        {
            return;
        }

        var role = inAdministrator ? StaffRole.Admin
            : wasInAdministrator && Role == StaffRole.Admin ? DefaultRoleFor(Type)
            : Role;
        if (role != Role)
        {
            Role = role;
            RotateSecurityStamp();
        }
    }
}
