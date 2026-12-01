using System.Globalization;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// The admin's alerts and the member change log in the sample data (Admin app, Dashboard and Members): two receptions
/// renewed the same member offline, a member edited on two PCs, stock below zero after offline sales, a refused new member,
/// offline sales that came in after the shift was closed.
/// </summary>
public sealed partial class SampleGymApi
{
    private readonly List<AlertDto> alerts = [];
    private readonly Dictionary<Guid, List<MemberChangeDto>> memberChanges = [];

    public Task<IReadOnlyList<AlertDto>> GetAlertsAsync(bool includeResolved = false, CancellationToken ct = default)
    {
        EnsureAlerts();
        return Task.FromResult<IReadOnlyList<AlertDto>>(alerts
            .Where(a => includeResolved || a.ResolvedAt is null)
            .OrderByDescending(a => a.At)
            .ToList());
    }

    public Task ResolveAlertAsync(long id, CancellationToken ct = default)
    {
        EnsureAlerts();
        var index = alerts.FindIndex(a => a.Id == id);
        if (index < 0)
        {
            throw NotFound("alert_not_found", "No such alert.");
        }

        alerts[index] = alerts[index] with { ResolvedAt = DateTime.UtcNow };
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MemberChangeDto>> GetMemberChangesAsync(Guid memberId, CancellationToken ct = default)
    {
        EnsureAlerts();
        var member = Member(memberId);
        if (!memberChanges.TryGetValue(member.Id, out var list))
        {
            list = SampleChanges(member);
            memberChanges[member.Id] = list;
        }

        return Task.FromResult<IReadOnlyList<MemberChangeDto>>(list.OrderByDescending(c => c.EditedAt).ToList());
    }

    /// <summary>The sample alerts and change log, built once on first use (after the members and items exist).</summary>
    private void EnsureAlerts()
    {
        if (alerts.Count > 0 || members.Count < 3 || products.Count == 0)
        {
            return;
        }

        var renewed = members[1];
        var edited = members[0];
        var low = products.OrderBy(p => p.Id).First();
        var morning = At(Today, 9, 40);
        alerts.Add(new AlertDto(
            1, AlertKinds.RenewedTwice, morning.AddMinutes(35), "Reception 2", renewed.Id, renewed.FullName, renewed.MemberNo, null, null, null,
            "رنا يوسف", SyncOpKinds.MemberRenew, null,
            string.Create(CultureInfo.InvariantCulture, $"kind=Membership;shown={Today.AddDays(3):yyyy-MM-dd};start={Today.AddMonths(1).AddDays(3):yyyy-MM-dd};end={Today.AddMonths(2).AddDays(3):yyyy-MM-dd}"),
            null));
        alerts.Add(new AlertDto(
            2, AlertKinds.MemberEditConflict, morning.AddMinutes(20), "Reception 1", edited.Id, edited.FullName, edited.MemberNo, null, null, null,
            "سارة منصور", SyncOpKinds.MemberUpdate, null, "earlier=Reception 2", null));
        alerts.Add(new AlertDto(
            3, AlertKinds.NegativeStock, morning.AddMinutes(10), "Cafeteria 2", null, null, null, low.Id, low.NameEn, low.NameAr,
            "هبة ناصر", SyncOpKinds.SaleCreate, null, "stock=-2", null));
        alerts.Add(new AlertDto(
            4, AlertKinds.OperationRejected, morning, "Reception 2", null, null, null, null, null, null,
            "رنا يوسف", SyncOpKinds.MemberCreate, "duplicate_national_no", "Another member already has this national number.", null));
        alerts.Add(new AlertDto(
            5, AlertKinds.SalesAfterShiftClose, morning.AddMinutes(-25), "Cafeteria 2", null, null, null, null, null, null,
            "هبة ناصر", SyncOpKinds.SaleCreate, null, "shift=12;currency=Usd;count=3;total=7.5", null));

        memberChanges[edited.Id] = SampleChanges(edited);
    }

    /// <summary>A member edited on two reception PCs offline (the later edit applied, the other replaced) and once by the admin.</summary>
    private List<MemberChangeDto> SampleChanges(MemberRow member)
    {
        var morning = At(Today, 9, 40);
        var before = new UpdateMemberRequest(member.FirstName, member.LastName, member.FatherName, member.MotherName, member.BirthDate, member.BirthPlace, member.NationalNo, "0944123000", member.Notes, member.Type);
        var second = before with { Phone = member.Phone ?? "0944123456" };
        var third = before with { Phone = "0944999888" };
        return
        [
            new MemberChangeDto(3, member.Id, morning.AddMinutes(12), morning.AddMinutes(20), "Reception 1", "سارة منصور", "Applied", second, before),
            new MemberChangeDto(2, member.Id, morning.AddMinutes(5), morning.AddMinutes(14), "Reception 2", "رنا يوسف", "Overwritten", third, before),
            new MemberChangeDto(1, member.Id, At(Today.AddDays(-30), 10, 0), At(Today.AddDays(-30), 10, 0), "Admin", "خالد الأحمد", "Applied", before, before with { Phone = "0944000000" }),
        ];
    }
}
