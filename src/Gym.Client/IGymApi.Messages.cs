using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

/// <summary>
/// Messages to the members' phones (v0.9, docs/PLAN.md "Messages"): sending and the log (<c>messages.send</c>), the templates,
/// the automatic messages and the settings (<c>messages.manage</c>). Only the server talks to Syriatel.
/// </summary>
public partial interface IGymApi
{
    /// <summary>Whether messages go out, the balance, what holds the queue up.</summary>
    Task<SmsStatusDto> GetSmsStatusAsync(CancellationToken ct = default);

    /// <summary>What the Send page offers: the templates in use, the plans, the state.</summary>
    Task<SmsOptionsDto> GetSmsOptionsAsync(CancellationToken ct = default);

    /// <summary>Members by name, phone or number, to pick them by hand.</summary>
    Task<IReadOnlyList<SmsMemberDto>> SearchSmsMembersAsync(string search, CancellationToken ct = default);

    /// <summary>What a sending would be: how many, how long, who has no number. Changes nothing.</summary>
    Task<SmsPreviewDto> PreviewSmsAsync(SmsSendRequest request, CancellationToken ct = default);

    /// <summary>Puts the messages in the queue (in test mode only in the log).</summary>
    Task<SmsBatchDto> SendSmsAsync(SmsSendRequest request, CancellationToken ct = default);

    /// <summary>The numbers of an audience, for an advertisement on Syriatel's own site.</summary>
    Task<SmsNumbersDto> GetSmsNumbersAsync(SmsSendRequest request, CancellationToken ct = default);

    /// <summary>Every message, the newest first.</summary>
    Task<SmsLogDto> GetSmsLogAsync(DateOnly? from = null, DateOnly? to = null, SmsState? state = null, SmsKind? kind = null, string? search = null, int page = 1, int pageSize = 50, CancellationToken ct = default);

    /// <summary>The messages per day or per month.</summary>
    Task<IReadOnlyList<SmsTotalDto>> GetSmsTotalsAsync(DateOnly from, DateOnly to, bool byMonth, CancellationToken ct = default);

    /// <summary>Sends failed messages again, as new ones.</summary>
    Task<SmsChangedDto> ResendSmsAsync(SmsIdsRequest request, CancellationToken ct = default);

    /// <summary>Cancels waiting messages (without ids: all of them).</summary>
    Task<SmsChangedDto> CancelSmsAsync(SmsIdsRequest request, CancellationToken ct = default);

    /// <summary>All templates, the stopped ones too.</summary>
    Task<IReadOnlyList<SmsTemplateDto>> GetSmsTemplatesAsync(CancellationToken ct = default);

    Task<SmsTemplateDto> CreateSmsTemplateAsync(SaveSmsTemplateRequest request, CancellationToken ct = default);

    Task<SmsTemplateDto> UpdateSmsTemplateAsync(int id, SaveSmsTemplateRequest request, CancellationToken ct = default);

    /// <summary>Deletes a template (one of the four ready ones is stopped instead).</summary>
    Task DeleteSmsTemplateAsync(int id, CancellationToken ct = default);

    /// <summary>The letter to Syriatel with these templates, to be stamped.</summary>
    Task<DocumentPrintDto> PrintSmsLetterAsync(IReadOnlyList<int> templateIds, CancellationToken ct = default);

    /// <summary>The automatic messages.</summary>
    Task<IReadOnlyList<SmsRuleDto>> GetSmsRulesAsync(CancellationToken ct = default);

    Task<SmsRuleDto> SaveSmsRuleAsync(SmsRuleKind kind, SaveSmsRuleRequest request, CancellationToken ct = default);

    /// <summary>Who would get an automatic message today.</summary>
    Task<SmsRulePreviewDto> PreviewSmsRuleAsync(SmsRuleKind kind, CancellationToken ct = default);

    /// <summary>The settings; of the password only whether one is set.</summary>
    Task<SmsSettingsDto> GetSmsSettingsAsync(CancellationToken ct = default);

    Task<SmsSettingsDto> SaveSmsSettingsAsync(SaveSmsSettingsRequest request, CancellationToken ct = default);

    /// <summary>Asks Syriatel about the account (balance, hours, right to use the API). Sends no message.</summary>
    Task<SmsCheckDto> CheckSmsAccountAsync(CancellationToken ct = default);

    /// <summary>Accepts the one certificate the check showed.</summary>
    Task<SmsSettingsDto> AcceptSmsCertificateAsync(AcceptSmsCertificateRequest request, CancellationToken ct = default);

    /// <summary>Sends one test message (in test mode only into the log).</summary>
    Task<SmsTrialDto> SendTrialSmsAsync(SmsTrialRequest request, CancellationToken ct = default);
}
