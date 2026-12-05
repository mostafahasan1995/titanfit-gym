namespace Gym.Contracts;

/// <summary>
/// Events the server pushes to every logged-in station over SignalR (<see cref="GymHubRoute.Path"/>). The method
/// names are the event names.
/// </summary>
public interface IGymHubClient
{
    Task CheckInRecorded(CheckInResultDto checkIn);

    Task MemberChanged(MemberChangedEvent change);

    Task StockChanged(StockChangedEvent change);

    Task ProductChanged(ProductChangedEvent change);

    Task SaleCompleted(SaleCompletedEvent sale);

    Task SettingsChanged(SettingsDto settings);

    /// <summary>The manager entered a new exchange rate (or the rounding step changed).</summary>
    Task ExchangeRateChanged(ExchangeRateStatusDto status);

    /// <summary>Data changed on the server (any write): the stations pull the changes into their local database.</summary>
    Task SyncChanged(SyncChangedEvent change);

    /// <summary>A staff member punched in or out (H1: the attendance pages and the kiosk's recent punches).</summary>
    Task StaffPunched(PunchDto punch);

    /// <summary>A position's permissions, a staff member's overrides, a position or a role changed (H2): reload the access.</summary>
    Task PermissionsChanged(PermissionsChangedEvent change);
}

public static class GymHubRoute
{
    public const string Path = "/hubs/gym";
}

public enum MemberChangeKind
{
    Created,
    Updated,
    Renewed,
    QrCodeReissued,
    PhotoChanged,
    TrainerLinkChanged,
    PrivateServiceChanged,

    /// <summary>Deleted (soft, H2).</summary>
    Deleted,

    /// <summary>Restored after a delete (H2).</summary>
    Restored,
}

/// <summary>Permissions changed (H2): of a position (<see cref="PositionId"/>), of a staff member (<see cref="StaffId"/>), or both null for several.</summary>
public sealed record PermissionsChangedEvent(int? PositionId = null, int? StaffId = null);

public sealed record MemberChangedEvent(Guid MemberId, MemberChangeKind Kind);

public sealed record StockChangedEvent(IReadOnlyList<StockLevelDto> Products);

public sealed record ProductChangedEvent(int ProductId);

public sealed record SaleCompletedEvent(long SaleId, long Number, string Station, decimal Total, DateTime At);
