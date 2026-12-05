namespace Gym.Station;

/// <summary>
/// H2 dynamic lists on a station: the payment methods and the custom fields are synced, so they are read from this PC's
/// copy (also offline); a member's custom field values travel with the member (the outbox). The pay item types, leave
/// types, pay rules and staff values are the manager's (server only): they need the server.
/// </summary>
public sealed partial class LocalFirstGymApi
{
    public Task<IReadOnlyList<PayItemTypeDto>> GetPayItemTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPayItemTypesAsync(includeInactive, c), ct);

    public Task<PayItemTypeDto> CreatePayItemTypeAsync(SavePayItemTypeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreatePayItemTypeAsync(request, c), ct);

    public Task<PayItemTypeDto> UpdatePayItemTypeAsync(int id, SavePayItemTypeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdatePayItemTypeAsync(id, request, c), ct);

    public Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetLeaveTypesAsync(includeInactive, c), ct);

    public Task<LeaveTypeDto> CreateLeaveTypeAsync(SaveLeaveTypeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreateLeaveTypeAsync(request, c), ct);

    public Task<LeaveTypeDto> UpdateLeaveTypeAsync(int id, SaveLeaveTypeRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdateLeaveTypeAsync(id, request, c), ct);

    public Task<IReadOnlyList<PaymentMethodDto>> GetPaymentMethodsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync(db => new ListService(db).PaymentMethodsAsync(includeInactive, ct), ct);

    public Task<PaymentMethodDto> CreatePaymentMethodAsync(SavePaymentMethodRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreatePaymentMethodAsync(request, c), ct);

    public Task<PaymentMethodDto> UpdatePaymentMethodAsync(int id, SavePaymentMethodRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdatePaymentMethodAsync(id, request, c), ct);

    public Task<IReadOnlyList<CustomFieldDto>> GetCustomFieldsAsync(CustomFieldEntity? entity = null, bool includeInactive = false, CancellationToken ct = default) =>
        ReadAsync(db => new ListService(db).CustomFieldsAsync(entity, includeInactive, ct), ct);

    public Task<CustomFieldDto> CreateCustomFieldAsync(SaveCustomFieldRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.CreateCustomFieldAsync(request, c), ct);

    public Task<CustomFieldDto> UpdateCustomFieldAsync(int id, SaveCustomFieldRequest request, CancellationToken ct = default) =>
        OnlineThenSync(c => remote.UpdateCustomFieldAsync(id, request, c), ct);

    public Task<IReadOnlyList<PayRuleDto>> GetPayRulesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetPayRulesAsync(includeInactive, c), ct);

    public Task<PayRuleDto> CreatePayRuleAsync(SavePayRuleRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.CreatePayRuleAsync(request, c), ct);

    public Task<PayRuleDto> UpdatePayRuleAsync(int id, SavePayRuleRequest request, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.UpdatePayRuleAsync(id, request, c), ct);

    public Task DeletePayRuleAsync(int id, CancellationToken ct = default) =>
        engine.OnlineAsync(async c =>
        {
            await remote.DeletePayRuleAsync(id, c);
            return true;
        }, ct);

    public Task<IReadOnlyList<CustomFieldValueDto>> GetStaffFieldsAsync(int staffId, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.GetStaffFieldsAsync(staffId, c), ct);

    public Task<IReadOnlyList<CustomFieldValueDto>> SetStaffFieldsAsync(int staffId, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct = default) =>
        engine.OnlineAsync(c => remote.SetStaffFieldsAsync(staffId, fields, c), ct);
}
