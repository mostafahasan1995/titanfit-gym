namespace Gym.Infrastructure.Services;

public sealed class SettingsService(GymDbContext db, GymClock clock)
{
    public async Task<GymSettings> GetAsync(CancellationToken ct = default) =>
        await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == GymSettings.SingletonId, ct) ?? new GymSettings();

    public async Task<int> GetExpiringSoonDaysAsync(CancellationToken ct = default) => (await GetAsync(ct)).ExpiringSoonDays;

    /// <summary>The currency prices are entered and shown in (also the currency of reports and the dashboard).</summary>
    public async Task<Currency> GetInputCurrencyAsync(CancellationToken ct = default) => (await GetAsync(ct)).InputCurrency;

    public async Task<SettingsDto> GetDtoAsync(CancellationToken ct = default) => ToDto(await GetAsync(ct));

    /// <summary>
    /// Saves the threshold, the fee (in the current input currency) and the rounding step. The input currency itself is
    /// changed by <see cref="CurrencyService"/>; a request made for another input currency is refused (409
    /// <c>currency_changed</c>), so a fee typed in dollars is never saved as pounds.
    /// </summary>
    public async Task<SettingsDto> UpdateAsync(SettingsDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = await db.Settings.FirstOrDefaultAsync(s => s.Id == GymSettings.SingletonId, ct);
        if (settings is null)
        {
            settings = new GymSettings();
            db.Settings.Add(settings);
        }

        if (request.InputCurrency != settings.InputCurrency)
        {
            throw new ConflictException(
                "currency_changed", $"The prices are in {settings.InputCurrency} now (changed meanwhile): load the settings again.");
        }

        settings.Update(request.ExpiringSoonDays, request.PrivateTrainingMonthlyFee, clock.UtcNow, request.SypRoundingStep);
        if (request.GymName is not null || request.WeekStartsOn is not null)
        {
            settings.SetGymNameAndWeek(request.GymName, request.WeekStartsOn, clock.UtcNow);
        }

        await db.SaveChangesAsync(ct);
        return ToDto(settings);
    }

    internal static SettingsDto ToDto(GymSettings s) =>
        new(s.ExpiringSoonDays, s.PrivateTrainingMonthlyFee, s.SypRoundingStep, s.InputCurrency, s.WeekStartsOn, s.GymName);
}
