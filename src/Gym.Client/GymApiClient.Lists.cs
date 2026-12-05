using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

// H2 dynamic lists, pay rules and staff custom fields (routes in docs/PLAN.md "API overview").
public sealed partial class GymApiClient
{
    public Task<IReadOnlyList<PayItemTypeDto>> GetPayItemTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PayItemTypeDto>>("api/lists/" + ListNames.PayItemTypes + Query(("includeInactive", includeInactive)), ct);

    public Task<PayItemTypeDto> CreatePayItemTypeAsync(SavePayItemTypeRequest request, CancellationToken ct = default) =>
        PostAsync<PayItemTypeDto>("api/lists/" + ListNames.PayItemTypes, request, ct);

    public Task<PayItemTypeDto> UpdatePayItemTypeAsync(int id, SavePayItemTypeRequest request, CancellationToken ct = default) =>
        SendAsync<PayItemTypeDto>(HttpMethod.Put, ListUrl(ListNames.PayItemTypes, id), request, ct);

    public Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<LeaveTypeDto>>("api/lists/" + ListNames.LeaveTypes + Query(("includeInactive", includeInactive)), ct);

    public Task<LeaveTypeDto> CreateLeaveTypeAsync(SaveLeaveTypeRequest request, CancellationToken ct = default) =>
        PostAsync<LeaveTypeDto>("api/lists/" + ListNames.LeaveTypes, request, ct);

    public Task<LeaveTypeDto> UpdateLeaveTypeAsync(int id, SaveLeaveTypeRequest request, CancellationToken ct = default) =>
        SendAsync<LeaveTypeDto>(HttpMethod.Put, ListUrl(ListNames.LeaveTypes, id), request, ct);

    public Task<IReadOnlyList<PaymentMethodDto>> GetPaymentMethodsAsync(bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PaymentMethodDto>>("api/lists/" + ListNames.PaymentMethods + Query(("includeInactive", includeInactive)), ct);

    public Task<PaymentMethodDto> CreatePaymentMethodAsync(SavePaymentMethodRequest request, CancellationToken ct = default) =>
        PostAsync<PaymentMethodDto>("api/lists/" + ListNames.PaymentMethods, request, ct);

    public Task<PaymentMethodDto> UpdatePaymentMethodAsync(int id, SavePaymentMethodRequest request, CancellationToken ct = default) =>
        SendAsync<PaymentMethodDto>(HttpMethod.Put, ListUrl(ListNames.PaymentMethods, id), request, ct);

    public Task<IReadOnlyList<CustomFieldDto>> GetCustomFieldsAsync(CustomFieldEntity? entity = null, bool includeInactive = false, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CustomFieldDto>>("api/lists/" + ListNames.CustomFields + Query(("entity", entity), ("includeInactive", includeInactive)), ct);

    public Task<CustomFieldDto> CreateCustomFieldAsync(SaveCustomFieldRequest request, CancellationToken ct = default) =>
        PostAsync<CustomFieldDto>("api/lists/" + ListNames.CustomFields, request, ct);

    public Task<CustomFieldDto> UpdateCustomFieldAsync(int id, SaveCustomFieldRequest request, CancellationToken ct = default) =>
        SendAsync<CustomFieldDto>(HttpMethod.Put, ListUrl(ListNames.CustomFields, id), request, ct);

    public Task<IReadOnlyList<PayRuleDto>> GetPayRulesAsync(bool includeInactive = true, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<PayRuleDto>>("api/pay-rules" + Query(("includeInactive", includeInactive)), ct);

    public Task<PayRuleDto> CreatePayRuleAsync(SavePayRuleRequest request, CancellationToken ct = default) => PostAsync<PayRuleDto>("api/pay-rules", request, ct);

    public Task<PayRuleDto> UpdatePayRuleAsync(int id, SavePayRuleRequest request, CancellationToken ct = default) =>
        SendAsync<PayRuleDto>(HttpMethod.Put, FormattableString.Invariant($"api/pay-rules/{id}"), request, ct);

    public Task DeletePayRuleAsync(int id, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Delete, FormattableString.Invariant($"api/pay-rules/{id}"), null, ct);

    public Task<IReadOnlyList<CustomFieldValueDto>> GetStaffFieldsAsync(int staffId, CancellationToken ct = default) =>
        GetAsync<IReadOnlyList<CustomFieldValueDto>>(FormattableString.Invariant($"api/staff/{staffId}/fields"), ct);

    public Task<IReadOnlyList<CustomFieldValueDto>> SetStaffFieldsAsync(int staffId, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct = default) =>
        SendAsync<IReadOnlyList<CustomFieldValueDto>>(HttpMethod.Put, FormattableString.Invariant($"api/staff/{staffId}/fields"), fields, ct);

    private static string ListUrl(string list, int id) => FormattableString.Invariant($"api/lists/{list}/{id}");
}
