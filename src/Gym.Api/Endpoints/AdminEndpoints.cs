using System.Net;
using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Api.Live;

namespace Gym.Api.Endpoints;

internal static class AdminEndpoints
{
    public static void MapAdminEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/dashboard", (DashboardService service, CancellationToken ct) => service.GetAsync(ct))
            .WithTags("Admin").RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Dashboard);

        // Date ranges are local days, both ends included (yyyy-MM-dd).
        var reports = api.MapGroup("/reports").WithTags("Reports").RequireAuthorization(Policies.AnyStaff);
        // v0.8 part 4: the dashboard's month figures come from the subscriptions and sales reports.
        reports.MapGet("/subscriptions", (DateOnly from, DateOnly to, ReportService service, CancellationToken ct) => service.SubscriptionsAsync(from, to, ct))
            .RequirePermission(PermissionNames.Reports, PermissionNames.Dashboard);
        reports.MapGet("/attendance", (DateOnly from, DateOnly to, ReportService service, CancellationToken ct) => service.AttendanceAsync(from, to, ct))
            .RequirePermission(PermissionNames.Reports);
        reports.MapGet("/sales", (DateOnly from, DateOnly to, ReportService service, CancellationToken ct) => service.SalesAsync(from, to, ct))
            .RequirePermission(PermissionNames.Reports, PermissionNames.Dashboard);

        var settings = api.MapGroup("/settings").WithTags("Settings");
        settings.MapGet("/", (SettingsService service, CancellationToken ct) => service.GetDtoAsync(ct)).RequireAuthorization(Policies.AnyStaff);
        settings.MapPut("/", async (SettingsDto request, SettingsService service, ExchangeRateService rates, LiveUpdates live, CancellationToken ct) =>
        {
            var updated = await service.UpdateAsync(request, ct);
            await live.SettingsChangedAsync(updated);
            await live.ExchangeRateChangedAsync(await rates.GetStatusAsync(ct)); // the rounding step is part of it
            return updated;
        }).RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Settings);

        // The input currency (US dollars or Syrian pounds): a change converts every price at one rate.
        settings.MapPut("/currency", async (ChangeCurrencyRequest request, ClaimsPrincipal user, CurrencyService service, ExchangeRateService rates, LiveUpdates live, CancellationToken ct) =>
        {
            var result = await service.ChangeAsync(request, user.StaffId(), ct);
            await live.SettingsChangedAsync(result.Settings);
            await live.ExchangeRateChangedAsync(await rates.GetStatusAsync(ct)); // the stations follow the input currency from it
            return result;
        }).RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Settings);
        settings.MapGet("/currency-changes", (CurrencyService service, CancellationToken ct) => service.ListAsync(ct))
            .RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.Settings, PermissionNames.ExchangeRate);

        // The daily exchange rate (Syrian pounds for 1 US dollar), entered by the manager. The newest one is in use.
        var rates = api.MapGroup("/exchange-rates").WithTags("Exchange rate");
        rates.MapGet("/current", (ExchangeRateService service, CancellationToken ct) => service.GetStatusAsync(ct))
            .RequireAuthorization(Policies.AnyStaff);
        rates.MapGet("/", (DateOnly? from, DateOnly? to, ExchangeRateService service, CancellationToken ct) => service.ListAsync(from, to, ct))
            .RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.ExchangeRate, PermissionNames.Settings);
        rates.MapPost("/", async (SetExchangeRateRequest request, ClaimsPrincipal user, ExchangeRateService service, LiveUpdates live, CancellationToken ct) =>
        {
            var rate = await service.SetAsync(request, user.StaffId(), ct);
            await live.ExchangeRateChangedAsync(await service.GetStatusAsync(ct));
            return Results.Created($"/api/exchange-rates/{rate.Id}", rate);
        }).RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.ExchangeRate);

        // "Keep same rate": today's entry with the value of the rate in use.
        rates.MapPost("/keep", async (ClaimsPrincipal user, ExchangeRateService service, LiveUpdates live, CancellationToken ct) =>
        {
            var rate = await service.KeepAsync(user.StaffId(), ct);
            await live.ExchangeRateChangedAsync(await service.GetStatusAsync(ct));
            return Results.Created($"/api/exchange-rates/{rate.Id}", rate);
        }).RequireAuthorization(Policies.AnyStaff).RequirePermission(PermissionNames.ExchangeRate);

        // The daily 11:00 reminder (Gym.Admin.exe --rate-reminder) runs on the server PC without a login: the rate status
        // without a token, but only from this PC itself (403 local_only from another one).
        rates.MapGet("/reminder", (HttpContext http, ExchangeRateService service, CancellationToken ct) =>
            IsFromThisPc(http.Connection)
                ? service.GetStatusAsync(ct)
                : throw new ForbiddenException("local_only", "Only the server PC itself may read this without a login."))
            .AllowAnonymous();
    }

    /// <summary>True for a request from the server PC itself (loopback, or its own address); false without a remote address.</summary>
    internal static bool IsFromThisPc(ConnectionInfo connection)
    {
        if (connection.RemoteIpAddress is not { } remote)
        {
            // No address: it cannot be shown to be this PC (the login-free kiosk and reminder depend on it).
            return false;
        }

        if (remote.IsIPv4MappedToIPv6)
        {
            remote = remote.MapToIPv4();
        }

        var local = connection.LocalIpAddress is { IsIPv4MappedToIPv6: true } mapped ? mapped.MapToIPv4() : connection.LocalIpAddress;
        return IPAddress.IsLoopback(remote) || remote.Equals(local);
    }
}
