using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client;

/// <summary>
/// H2 dynamic lists (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): the lists (any login reads; the
/// <c>lists</c> permission changes), the recurring pay rules (<c>finance.pay</c>) and the staff custom field values
/// (<c>staff</c>). A member's custom field values travel with the member (<see cref="CreateMemberRequest.Fields"/>,
/// <see cref="UpdateMemberRequest.Fields"/>, <see cref="MemberDto.Fields"/>).
/// </summary>
public partial interface IGymApi
{
    /// <summary>The types of allowances and deductions (one-off and recurring), by their order.</summary>
    Task<IReadOnlyList<PayItemTypeDto>> GetPayItemTypesAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<PayItemTypeDto> CreatePayItemTypeAsync(SavePayItemTypeRequest request, CancellationToken ct = default);

    Task<PayItemTypeDto> UpdatePayItemTypeAsync(int id, SavePayItemTypeRequest request, CancellationToken ct = default);

    /// <summary>The leave types (the built-in annual, sick, unpaid and the manager's own).</summary>
    Task<IReadOnlyList<LeaveTypeDto>> GetLeaveTypesAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<LeaveTypeDto> CreateLeaveTypeAsync(SaveLeaveTypeRequest request, CancellationToken ct = default);

    /// <summary>Edits a leave type (a built-in one only its names and order: <c>built_in_type</c>).</summary>
    Task<LeaveTypeDto> UpdateLeaveTypeAsync(int id, SaveLeaveTypeRequest request, CancellationToken ct = default);

    /// <summary>The payment methods (a station reads its copy, also offline).</summary>
    Task<IReadOnlyList<PaymentMethodDto>> GetPaymentMethodsAsync(bool includeInactive = false, CancellationToken ct = default);

    Task<PaymentMethodDto> CreatePaymentMethodAsync(SavePaymentMethodRequest request, CancellationToken ct = default);

    /// <summary>Edits a payment method (cash stays active: <c>built_in_type</c>).</summary>
    Task<PaymentMethodDto> UpdatePaymentMethodAsync(int id, SavePaymentMethodRequest request, CancellationToken ct = default);

    /// <summary>The custom fields of members and / or staff, by their order (a station reads its copy, also offline).</summary>
    Task<IReadOnlyList<CustomFieldDto>> GetCustomFieldsAsync(CustomFieldEntity? entity = null, bool includeInactive = false, CancellationToken ct = default);

    Task<CustomFieldDto> CreateCustomFieldAsync(SaveCustomFieldRequest request, CancellationToken ct = default);

    Task<CustomFieldDto> UpdateCustomFieldAsync(int id, SaveCustomFieldRequest request, CancellationToken ct = default);

    /// <summary>The recurring pay rules (with the inactive ones unless told otherwise).</summary>
    Task<IReadOnlyList<PayRuleDto>> GetPayRulesAsync(bool includeInactive = true, CancellationToken ct = default);

    Task<PayRuleDto> CreatePayRuleAsync(SavePayRuleRequest request, CancellationToken ct = default);

    Task<PayRuleDto> UpdatePayRuleAsync(int id, SavePayRuleRequest request, CancellationToken ct = default);

    /// <summary>Removes a rule (the drafts lose its lines; paid months keep them).</summary>
    Task DeletePayRuleAsync(int id, CancellationToken ct = default);

    /// <summary>A staff member's custom field values.</summary>
    Task<IReadOnlyList<CustomFieldValueDto>> GetStaffFieldsAsync(int staffId, CancellationToken ct = default);

    /// <summary>Sets a staff member's custom field values (a blank value clears it; the fields not listed keep theirs).</summary>
    Task<IReadOnlyList<CustomFieldValueDto>> SetStaffFieldsAsync(int staffId, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct = default);
}
