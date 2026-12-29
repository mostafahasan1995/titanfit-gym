using System.Security.Claims;
using Gym.Api.Auth;

namespace Gym.Api.Endpoints;

/// <summary>
/// Messages to the members' phones (v0.9, docs/PLAN.md "Messages"): sending, the file of numbers and the log need
/// <see cref="PermissionNames.MessagesSend"/>; the templates, the automatic messages and the settings
/// <see cref="PermissionNames.MessagesManage"/>. No answer ever has the password in it.
/// </summary>
internal static class MessageEndpoints
{
    public static void MapMessageEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/messages").WithTags("Messages").RequireAuthorization(Policies.AnyStaff);
        var any = group.MapGroup("").RequirePermission(PermissionNames.MessagesSend, PermissionNames.MessagesManage);
        var send = group.MapGroup("").RequirePermission(PermissionNames.MessagesSend);
        var manage = group.MapGroup("").RequirePermission(PermissionNames.MessagesManage);

        any.MapGet("/status", (SmsSettingsService service, CancellationToken ct) => service.StatusAsync(ct));
        any.MapGet("/log", (
                DateOnly? from, DateOnly? to, SmsState? state, SmsKind? kind, string? search, int? page, int? pageSize, SmsLogService service, CancellationToken ct) =>
            service.ListAsync(new SmsLogFilter(from, to, state, kind, search), page ?? 1, pageSize ?? 50, ct));
        any.MapGet("/totals", (DateOnly from, DateOnly to, bool? byMonth, SmsLogService service, CancellationToken ct) =>
            service.TotalsAsync(from, to, byMonth ?? false, ct));

        send.MapGet("/options", (SmsSendService service, CancellationToken ct) => service.OptionsAsync(ct));
        send.MapGet("/members", (string? search, SmsSendService service, CancellationToken ct) => service.SearchAsync(search, ct));
        send.MapPost("/preview", (SmsSendRequest request, SmsSendService service, CancellationToken ct) => service.PreviewAsync(request, ct));
        send.MapPost("/send", (SmsSendRequest request, ClaimsPrincipal user, SmsSendService service, CancellationToken ct) =>
            service.SendAsync(request, user.StaffId(), ct));
        send.MapPost("/numbers", (SmsSendRequest request, ClaimsPrincipal user, SmsSendService service, CancellationToken ct) =>
            service.NumbersAsync(request, user.StaffId(), ct));
        send.MapPost("/resend", (SmsIdsRequest request, ClaimsPrincipal user, SmsLogService service, CancellationToken ct) =>
            service.ResendAsync(request, user.StaffId(), ct));
        send.MapPost("/cancel", (SmsIdsRequest request, ClaimsPrincipal user, SmsLogService service, CancellationToken ct) =>
            service.CancelAsync(request, user.StaffId(), ct));

        manage.MapGet("/templates", (SmsTemplateService service, CancellationToken ct) => service.ListAsync(ct));
        manage.MapPost("/templates", (SaveSmsTemplateRequest request, ClaimsPrincipal user, SmsTemplateService service, CancellationToken ct) =>
            service.CreateAsync(request, user.StaffId(), ct));
        manage.MapPut("/templates/{id:int}", (int id, SaveSmsTemplateRequest request, ClaimsPrincipal user, SmsTemplateService service, CancellationToken ct) =>
            service.UpdateAsync(id, request, user.StaffId(), ct));
        manage.MapDelete("/templates/{id:int}", async (int id, ClaimsPrincipal user, SmsTemplateService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, user.StaffId(), ct);
            return Results.NoContent();
        });
        manage.MapGet("/templates/letter", (int[] ids, SmsTemplateService service, CancellationToken ct) => service.LetterAsync(ids, ct));

        manage.MapGet("/rules", (SmsRuleService service, CancellationToken ct) => service.ListAsync(ct));
        manage.MapPut("/rules/{kind}", (SmsRuleKind kind, SaveSmsRuleRequest request, ClaimsPrincipal user, SmsRuleService service, CancellationToken ct) =>
            service.SaveAsync(kind, request, user.StaffId(), ct));
        manage.MapGet("/rules/{kind}/today", (SmsRuleKind kind, SmsRuleService service, CancellationToken ct) => service.PreviewAsync(kind, ct));

        manage.MapGet("/settings", (SmsSettingsService service, CancellationToken ct) => service.GetAsync(ct));
        manage.MapPut("/settings", (SaveSmsSettingsRequest request, ClaimsPrincipal user, SmsSettingsService service, CancellationToken ct) =>
            service.SaveAsync(request, user.StaffId(), ct));
        manage.MapPost("/settings/check", (SmsSettingsService service, CancellationToken ct) => service.CheckAsync(ct));
        manage.MapPost("/settings/certificate", (AcceptSmsCertificateRequest request, ClaimsPrincipal user, SmsSettingsService service, CancellationToken ct) =>
            service.AcceptCertificateAsync(request, user.StaffId(), ct));
        manage.MapPost("/settings/trial", (SmsTrialRequest request, ClaimsPrincipal user, SmsSettingsService service, CancellationToken ct) =>
            service.TrialAsync(request, user.StaffId(), ct));
    }
}
