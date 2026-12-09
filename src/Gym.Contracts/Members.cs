namespace Gym.Contracts;

public sealed record MemberDto(
    Guid Id,
    int MemberNo,
    string MemberNoText,
    MemberType Type,
    string FirstName,
    string? FatherName,
    string LastName,
    string? MotherName,
    string FullName,
    DateOnly? BirthDate,
    string? BirthPlace,
    string? NationalNo,
    string? Phone,
    string? Notes,
    string? PhotoUrl,
    string QrCode,
    Guid? PrivateTrainerId,
    string? PrivateTrainerName,
    SubscriptionStatusDto? Membership,
    SubscriptionStatusDto? PrivateService,
    DateTime CreatedAt,
    long Version = 0,
    int FingerprintCount = 0,
    DeletedInfoDto? Deleted = null,
    IReadOnlyList<CustomFieldValueDto>? Fields = null)
{
    /// <summary>Deleted (soft, H2): hidden from searches, refused at check-in, Restore brings him back.</summary>
    public bool IsDeleted => Deleted is not null;
}

/// <summary>When a member or staff member was deleted (soft, H2), by whom, and the note.</summary>
public sealed record DeletedInfoDto(DateTime At, int? ById, string? By, string? Note);

public sealed record MemberSummary(
    Guid Id,
    int MemberNo,
    string MemberNoText,
    MemberType Type,
    string FullName,
    string? Phone,
    string? NationalNo,
    string? PhotoUrl,
    Guid? PrivateTrainerId,
    SubscriptionStatusDto? Membership,
    DateTime? DeletedAt = null)
{
    public bool IsDeleted => DeletedAt is not null;
}

/// <summary>New member. With a <see cref="PlanId"/> the first membership is paid at once.</summary>
public sealed record CreateMemberRequest(
    string FirstName,
    string LastName,
    string? FatherName = null,
    string? MotherName = null,
    DateOnly? BirthDate = null,
    string? BirthPlace = null,
    string? NationalNo = null,
    string? Phone = null,
    string? Notes = null,
    MemberType Type = MemberType.Regular,
    int? PlanId = null,
    Guid? PrivateTrainerId = null,
    PaymentRequest? Payment = null,
    IReadOnlyList<CustomFieldValueDto>? Fields = null);

public sealed record UpdateMemberRequest(
    string FirstName,
    string LastName,
    string? FatherName = null,
    string? MotherName = null,
    DateOnly? BirthDate = null,
    string? BirthPlace = null,
    string? NationalNo = null,
    string? Phone = null,
    string? Notes = null,
    MemberType Type = MemberType.Regular,
    long? BaseVersion = null,
    IReadOnlyList<CustomFieldValueDto>? Fields = null);

public sealed record RenewRequest(int PlanId, PaymentRequest? Payment = null);

public sealed record QrCodeResponse(string QrCode);

/// <summary>
/// One paid period. A membership's length is <see cref="Days"/> (v0.8; <see cref="Months"/> is 0, or the months it was sold
/// with before v0.8); the private training service's is <see cref="Months"/> (<see cref="Days"/> 0).
/// </summary>
public sealed record SubscriptionDto(
    int Id,
    Guid MemberId,
    SubscriptionKind Kind,
    int? PlanId,
    int Months,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal PricePaid,
    int CreatedById,
    string CreatedBy,
    DateTime CreatedAt,
    Currency Currency = Currency.Usd,
    decimal PaidAmount = 0,
    decimal? ExchangeRate = null,
    Currency PriceCurrency = Currency.Usd,
    int? PaymentMethodId = null,
    int Days = 0);

public sealed record PrivateTrainerDto(
    Guid Id,
    int MemberNo,
    string MemberNoText,
    string FullName,
    string? Phone,
    string? PhotoUrl,
    int ClientCount,
    SubscriptionStatusDto? Membership,
    SubscriptionStatusDto? PrivateService);

/// <summary>Buys or renews the private training service: price = months × the monthly fee in the settings.</summary>
public sealed record PrivateServiceRequest(int Months, PaymentRequest? Payment = null);
