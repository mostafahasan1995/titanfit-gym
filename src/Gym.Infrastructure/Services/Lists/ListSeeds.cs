namespace Gym.Infrastructure.Services;

/// <summary>
/// The built-in rows of the H2 lists, added at the start when missing (by code; the manager cannot delete them): the pay
/// item types (bonus, allowance, deduction, social insurance), the leave types (annual, sick, unpaid) and the payment
/// methods (cash, card, transfer).
/// </summary>
public static class ListSeeds
{
    public static async Task SeedAsync(GymDbContext db, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        var payCodes = await db.PayItemTypes.Where(t => t.Code != null).Select(t => t.Code!).ToListAsync(ct);
        db.PayItemTypes.AddRange(PayItemType.Defaults().Where(t => !payCodes.Contains(t.Code!)));
        var leaveCodes = await db.LeaveTypes.Where(t => t.Code != null).Select(t => t.Code!).ToListAsync(ct);
        db.LeaveTypes.AddRange(LeaveTypeEntry.Defaults().Where(t => !leaveCodes.Contains(t.Code!)));
        var methodCodes = await db.PaymentMethods.Where(m => m.Code != null).Select(m => m.Code!).ToListAsync(ct);
        db.PaymentMethods.AddRange(PaymentMethod.Defaults().Where(m => !methodCodes.Contains(m.Code!)));
        await db.SaveChangesAsync(ct);

        // Leaves from before H2 get the built-in type of their kind.
        if (await db.Leaves.AnyAsync(l => l.LeaveTypeId == null, ct))
        {
            var builtIn = await db.LeaveTypes.Where(t => t.Code != null).ToDictionaryAsync(t => t.Code!, t => t.Id, ct);
            foreach (var leave in await db.Leaves.Where(l => l.LeaveTypeId == null).ToListAsync(ct))
            {
                leave.LeaveTypeId = builtIn.TryGetValue(LeaveTypeCodes.CodeOf(leave.Type), out var typeId) ? typeId : null;
            }

            await db.SaveChangesAsync(ct);
        }
    }
}
