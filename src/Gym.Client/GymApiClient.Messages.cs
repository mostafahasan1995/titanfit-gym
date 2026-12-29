using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

// Messages to the members' phones (v0.9; routes in docs/PLAN.md "API overview").
public sealed partial class GymApiClient
{
    public Task<SmsStatusDto> GetSmsStatusAsync(CancellationToken ct = default) =>
        GetAsync<SmsStatusDto>("api/messages/status", ct);

    public Task<SmsOptionsDto> GetSmsOptionsAsync(CancellationToken ct = default) =>
        GetAsync<SmsOptionsDto>("api/messages/options", ct);

    public Task<IReadOnlyList<SmsMemberDto>> SearchSmsMembersAsync(string search, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SmsMemberDto>>("api/messages/members" + Query(("search", search)), ct);

    public Task<SmsPreviewDto> PreviewSmsAsync(SmsSendRequest request, CancellationToken ct = default) =>
        PostAsync<SmsPreviewDto>("api/messages/preview", request, ct);

    public Task<SmsBatchDto> SendSmsAsync(SmsSendRequest request, CancellationToken ct = default) =>
        PostAsync<SmsBatchDto>("api/messages/send", request, ct);

    public Task<SmsNumbersDto> GetSmsNumbersAsync(SmsSendRequest request, CancellationToken ct = default) =>
        PostAsync<SmsNumbersDto>("api/messages/numbers", request, ct);

    public Task<SmsLogDto> GetSmsLogAsync(DateOnly? from = null, DateOnly? to = null, SmsState? state = null, SmsKind? kind = null, string? search = null, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        GetAsync<SmsLogDto>(
            "api/messages/log" + Query(("from", from), ("to", to), ("state", state), ("kind", kind), ("search", search), ("page", page), ("pageSize", pageSize)), ct);

    public Task<IReadOnlyList<SmsTotalDto>> GetSmsTotalsAsync(DateOnly from, DateOnly to, bool byMonth, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SmsTotalDto>>("api/messages/totals" + Query(("from", from), ("to", to), ("byMonth", byMonth)), ct);

    public Task<SmsChangedDto> ResendSmsAsync(SmsIdsRequest request, CancellationToken ct = default) =>
        PostAsync<SmsChangedDto>("api/messages/resend", request, ct);

    public Task<SmsChangedDto> CancelSmsAsync(SmsIdsRequest request, CancellationToken ct = default) =>
        PostAsync<SmsChangedDto>("api/messages/cancel", request, ct);

    public Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SmsTemplateDto>>("api/messages/templates", ct);

    public Task<SmsTemplateDto> CreateSmsTemplateAsync(SaveSmsTemplateRequest request, CancellationToken ct = default) =>
        PostAsync<SmsTemplateDto>("api/messages/templates", request, ct);

    public Task<SmsTemplateDto> UpdateSmsTemplateAsync(int id, SaveSmsTemplateRequest request, CancellationToken ct = default) =>
        SendAsync<SmsTemplateDto>(HttpMethod.Put, FormattableString.Invariant($"api/messages/templates/{id}"), request, ct);

    public Task DeleteSmsTemplateAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/messages/templates/{id}"), null, ct);

    public Task<DocumentPrintDto> PrintSmsLetterAsync(IReadOnlyList<int> templateIds, CancellationToken ct = default) =>
        GetAsync<DocumentPrintDto>(
            "api/messages/templates/letter?" + string.Join('&', templateIds.Select(id => FormattableString.Invariant($"ids={id}"))), ct);

    public Task<IReadOnlyList<SmsRuleDto>> GetSmsRulesAsync(CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<SmsRuleDto>>("api/messages/rules", ct);

    public Task<SmsRuleDto> SaveSmsRuleAsync(SmsRuleKind kind, SaveSmsRuleRequest request, CancellationToken ct = default) =>
        SendAsync<SmsRuleDto>(HttpMethod.Put, "api/messages/rules/" + kind, request, ct);

    public Task<SmsRulePreviewDto> PreviewSmsRuleAsync(SmsRuleKind kind, CancellationToken ct = default) =>
        GetAsync<SmsRulePreviewDto>("api/messages/rules/" + kind + "/today", ct);

    public Task<SmsSettingsDto> GetSmsSettingsAsync(CancellationToken ct = default) =>
        GetAsync<SmsSettingsDto>("api/messages/settings", ct);

    public Task<SmsSettingsDto> SaveSmsSettingsAsync(SaveSmsSettingsRequest request, CancellationToken ct = default) =>
        SendAsync<SmsSettingsDto>(HttpMethod.Put, "api/messages/settings", request, ct);

    public Task<SmsCheckDto> CheckSmsAccountAsync(CancellationToken ct = default) =>
        PostAsync<SmsCheckDto>("api/messages/settings/check", null, ct);

    public Task<SmsSettingsDto> AcceptSmsCertificateAsync(AcceptSmsCertificateRequest request, CancellationToken ct = default) =>
        PostAsync<SmsSettingsDto>("api/messages/settings/certificate", request, ct);

    public Task<SmsTrialDto> SendTrialSmsAsync(SmsTrialRequest request, CancellationToken ct = default) =>
        PostAsync<SmsTrialDto>("api/messages/settings/trial", request, ct);
}
