using Gym.Infrastructure.Services;
using Gym.Infrastructure.Storage;
using Gym.Infrastructure.Sync;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// Applies the migrations (creating the database if needed) and adds the default plans and categories once. H2: encrypts
/// the fingerprint templates still stored plain (with the server's <paramref name="cipher"/>).
/// </summary>
public sealed class DatabaseInitializer(GymDbContext db, FingerprintCipher? cipher = null)
{
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await db.Database.MigrateAsync(ct);
        await SeedDefaultsAsync(ct);
        await new FingerprintService(db, new GymClock(TimeProvider.System), cipher).EncryptStoredAsync(ct);
    }

    public async Task SeedDefaultsAsync(CancellationToken ct = default)
    {
        if (!await db.Plans.AnyAsync(ct))
        {
            db.Plans.AddRange(Plan.Defaults());
        }

        if (!await db.ProductCategories.AnyAsync(ct))
        {
            db.ProductCategories.AddRange(ProductCategory.Defaults());
        }

        await SeedHrAsync(ct);
        await Gym.Infrastructure.Services.ListSeeds.SeedAsync(db, ct);
        await Gym.Infrastructure.Services.DocumentSeeds.SeedAsync(db, DateTime.UtcNow, ct);
        await Gym.Infrastructure.Services.SmsSeeds.SeedAsync(db, DateTime.UtcNow, ct);

        // The database's identity for the stations' copies (a restore gives it a new one: restore-backup.ps1).
        if (!await db.SyncMeta.AnyAsync(ct))
        {
            db.SyncMeta.Add(new SyncMeta { Id = SyncMeta.SingletonId, Epoch = Guid.NewGuid() });
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// H1, once: the 11 positions with their first terms (salary 0 until the owner gives the amounts; 208 hours, 143 for the
    /// trainers; leave 14 days; multiplier 1), the existing staff mapped onto them by type, the 5 work shifts and the
    /// expense categories.
    /// </summary>
    private async Task SeedHrAsync(CancellationToken ct)
    {
        if (!await db.Positions.AnyAsync(ct))
        {
            var positions = Position.Defaults().ToList();
            db.Positions.AddRange(positions);
            await db.SaveChangesAsync(ct);
            foreach (var position in positions)
            {
                db.PositionTerms.Add(new PositionTerms
                {
                    PositionId = position.Id,
                    EffectiveMonth = new DateOnly(2000, 1, 1),
                    MonthlySalary = 0m,
                    Currency = (await db.Settings.AsNoTracking().FirstOrDefaultAsync(ct))?.InputCurrency ?? Currency.Usd,
                    MonthlyHours = position.ShiftGroup == ShiftGroup.Trainers ? HrDefaults.MonthlyHoursTrainers : HrDefaults.MonthlyHoursStaff,
                    OvertimeMultiplier = HrDefaults.OvertimeMultiplier,
                    AnnualLeaveDays = HrDefaults.AnnualLeaveDays,
                });
            }

            // Staff made inactive before H1 have no last day: their employment ends at their last sign-in (or when they were
            // added), so they do not count as absent in every later month.
            foreach (var gone in await db.Staff.Where(s => !s.IsActive && s.EndedOn == null).ToListAsync(ct))
            {
                gone.EndedOn = DateOnly.FromDateTime((gone.LastLoginAt ?? gone.CreatedAt).ToLocalTime());
            }

            // H2: the seeded positions' permissions (the Receptionist and the Cashier; the Administrator has everything).
            foreach (var position in positions)
            {
                foreach (var name in PermissionService.DefaultsFor(position.Code))
                {
                    db.PositionPermissions.Add(new PositionPermission { PositionId = position.Id, Name = name, GrantedAt = DateTime.UtcNow });
                }
            }

            var byCode = positions.Where(p => p.Code is not null).ToDictionary(p => p.Code!, p => p.Id);
            foreach (var staff in await db.Staff.Where(s => s.PositionId == null && s.Type != StaffType.Other).ToListAsync(ct))
            {
                staff.PositionId = byCode.GetValueOrDefault(PositionCodes.ForStaffType(staff.Type));
            }
        }

        if (!await db.WorkShifts.AnyAsync(ct))
        {
            db.WorkShifts.AddRange(WorkShift.Defaults());
        }

        if (!await db.ExpenseCategories.AnyAsync(ct))
        {
            db.ExpenseCategories.AddRange(ExpenseCategory.Defaults());
        }
    }
}
