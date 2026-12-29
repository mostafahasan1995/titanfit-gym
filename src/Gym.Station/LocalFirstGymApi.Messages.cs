using Gym.Contracts;
using Gym.Domain;

namespace Gym.Station;

// Messages to the members' phones (v0.9): all of it needs the server, nothing is kept on this PC.
public sealed partial class LocalFirstGymApi
{
    public Task<SmsStatusDto> GetSmsStatusAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsStatusAsync(c), ct);

    public Task<SmsOptionsDto> GetSmsOptionsAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsOptionsAsync(c), ct);

    public Task<IReadOnlyList<SmsMemberDto>> SearchSmsMembersAsync(string search, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SearchSmsMembersAsync(search, c), ct);

    public Task<SmsPreviewDto> PreviewSmsAsync(SmsSendRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.PreviewSmsAsync(request, c), ct);

    public Task<SmsBatchDto> SendSmsAsync(SmsSendRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SendSmsAsync(request, c), ct);

    public Task<SmsNumbersDto> GetSmsNumbersAsync(SmsSendRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsNumbersAsync(request, c), ct);

    public Task<SmsLogDto> GetSmsLogAsync(DateOnly? from = null, DateOnly? to = null, SmsState? state = null, SmsKind? kind = null, string? search = null, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsLogAsync(from, to, state, kind, search, page, pageSize, c), ct);

    public Task<IReadOnlyList<SmsTotalDto>> GetSmsTotalsAsync(DateOnly from, DateOnly to, bool byMonth, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsTotalsAsync(from, to, byMonth, c), ct);

    public Task<SmsChangedDto> ResendSmsAsync(SmsIdsRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.ResendSmsAsync(request, c), ct);

    public Task<SmsChangedDto> CancelSmsAsync(SmsIdsRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CancelSmsAsync(request, c), ct);

    public Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsTemplatesAsync(c), ct);

    public Task<SmsTemplateDto> CreateSmsTemplateAsync(SaveSmsTemplateRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateSmsTemplateAsync(request, c), ct);

    public Task<SmsTemplateDto> UpdateSmsTemplateAsync(int id, SaveSmsTemplateRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateSmsTemplateAsync(id, request, c), ct);

    public Task DeleteSmsTemplateAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(async c =>
        {
            await remote.DeleteSmsTemplateAsync(id, c);
            return true;
        }, ct);

    public Task<DocumentPrintDto> PrintSmsLetterAsync(IReadOnlyList<int> templateIds, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.PrintSmsLetterAsync(templateIds, c), ct);

    public Task<IReadOnlyList<SmsRuleDto>> GetSmsRulesAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsRulesAsync(c), ct);

    public Task<SmsRuleDto> SaveSmsRuleAsync(SmsRuleKind kind, SaveSmsRuleRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SaveSmsRuleAsync(kind, request, c), ct);

    public Task<SmsRulePreviewDto> PreviewSmsRuleAsync(SmsRuleKind kind, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.PreviewSmsRuleAsync(kind, c), ct);

    public Task<SmsSettingsDto> GetSmsSettingsAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetSmsSettingsAsync(c), ct);

    public Task<SmsSettingsDto> SaveSmsSettingsAsync(SaveSmsSettingsRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SaveSmsSettingsAsync(request, c), ct);

    public Task<SmsCheckDto> CheckSmsAccountAsync(CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CheckSmsAccountAsync(c), ct);

    public Task<SmsSettingsDto> AcceptSmsCertificateAsync(AcceptSmsCertificateRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.AcceptSmsCertificateAsync(request, c), ct);

    public Task<SmsTrialDto> SendTrialSmsAsync(SmsTrialRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SendTrialSmsAsync(request, c), ct);
}
