namespace Gym.Contracts;

public sealed record StaffDto(
    int Id,
    string FullName,
    string? Phone,
    StaffType Type,
    bool IsActive,
    string? Username,
    StaffRole? Role,
    bool CanLogIn,
    DateTime CreatedAt,
    DateTime? LastLoginAt,
    int? PositionId = null,
    DeletedInfoDto? Deleted = null,
    string? PhotoUrl = null)
{
    /// <summary>Deleted (soft, H2): hidden from the lists, login refused, kiosk scans not recorded.</summary>
    public bool IsDeleted => Deleted is not null;

    /// <summary>v0.8: he has a photo (<see cref="PhotoUrl"/>: <c>api/staff/{id}/photo?v=…</c>, a new one with every photo).</summary>
    public bool HasPhoto => PhotoUrl is not null;
}

/// <summary>
/// New staff member. The login is optional: leave <see cref="Username"/> empty for none. With a
/// <see cref="PositionId"/> (H1) the staff type is the position's.
/// </summary>
public sealed record CreateStaffRequest(
    string FullName,
    StaffType Type,
    string? Phone = null,
    string? Username = null,
    string? Password = null,
    StaffRole? Role = null,
    int? PositionId = null);

/// <summary>
/// An empty <see cref="Username"/> removes the login. With a <see cref="PositionId"/> (H1) the staff type is the
/// position's; null keeps the position he has. <see cref="EndedOn"/> (H1): his last day when given; otherwise making him
/// inactive ends his employment today (unless a last day was set), and making him active again clears it.
/// </summary>
public sealed record UpdateStaffRequest(
    string FullName,
    StaffType Type,
    bool IsActive = true,
    string? Phone = null,
    string? Username = null,
    StaffRole? Role = null,
    int? PositionId = null,
    DateOnly? EndedOn = null);

public sealed record ResetPasswordRequest(string NewPassword);

public sealed record RatingDto(
    int Id,
    int StaffId,
    string StaffName,
    int Year,
    int Month,
    int Stars,
    string? Note,
    string RatedBy,
    DateTime UpdatedAt);

public sealed record SetRatingRequest(int Stars, string? Note = null);
