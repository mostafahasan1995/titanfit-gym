using System.Text.Json;

namespace Gym.Infrastructure.Services;

/// <summary>
/// The dynamic lists of H2 (docs/PLAN.md "Dynamic staff, lists and network (H2)", decision 4): pay item types, leave types,
/// payment methods and custom field definitions. Built-in rows keep their code; the built-in leave types keep their flags
/// and, like cash, stay active (<c>built_in_type</c>); everything else the manager adds, renames, orders and deactivates.
/// An inactive row stays on the records that use it. Also runs on a station (the synced payment methods and fields).
/// </summary>
public sealed class ListService(GymDbContext db)
{
    // Pay item types

    public async Task<IReadOnlyList<PayItemTypeDto>> PayItemTypesAsync(bool includeInactive, CancellationToken ct = default) =>
        (await db.PayItemTypes.AsNoTracking().Where(t => includeInactive || t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct))
            .Select(ToDto).ToList();

    public async Task<PayItemTypeDto> CreatePayItemTypeAsync(SavePayItemTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = new PayItemType { Kind = Guard.Defined(request.Kind, "Kind") };
        Apply(type, request);
        db.PayItemTypes.Add(type);
        await db.SaveChangesAsync(ct);
        return ToDto(type);
    }

    public async Task<PayItemTypeDto> UpdatePayItemTypeAsync(int id, SavePayItemTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = await db.PayItemTypes.FindAsync([id], ct) ?? throw NotFound("pay_item_type_not_found", id);
        if (type.Code is null)
        {
            type.Kind = Guard.Defined(request.Kind, "Kind");
        }

        Apply(type, request);
        await db.SaveChangesAsync(ct);
        return ToDto(type);
    }

    // Leave types

    public async Task<IReadOnlyList<LeaveTypeDto>> LeaveTypesAsync(bool includeInactive, CancellationToken ct = default) =>
        (await db.LeaveTypes.AsNoTracking().Where(t => includeInactive || t.IsActive).OrderBy(t => t.SortOrder).ThenBy(t => t.Id).ToListAsync(ct))
            .Select(ToDto).ToList();

    public async Task<LeaveTypeDto> CreateLeaveTypeAsync(SaveLeaveTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = new LeaveTypeEntry { Paid = request.Paid, FromAnnualBalance = request.FromAnnualBalance };
        Apply(type, request);
        db.LeaveTypes.Add(type);
        await db.SaveChangesAsync(ct);
        return ToDto(type);
    }

    public async Task<LeaveTypeDto> UpdateLeaveTypeAsync(int id, SaveLeaveTypeRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var type = await db.LeaveTypes.FindAsync([id], ct) ?? throw NotFound("leave_type_not_found", id);
        if (type.BuiltIn is { } kind)
        {
            // Annual, sick and unpaid are the H1 rules themselves: their flags stay and they stay in the list.
            if ((request.Paid, request.FromAnnualBalance) != LeaveTypeCodes.FlagsOf(kind) || !request.IsActive)
            {
                throw new DomainException("built_in_type", "A built-in leave type keeps its rules and stays active; it can be renamed.");
            }
        }
        else
        {
            type.Paid = request.Paid;
            type.FromAnnualBalance = request.FromAnnualBalance;
        }

        Apply(type, request);
        await db.SaveChangesAsync(ct);
        return ToDto(type);
    }

    // Payment methods

    public async Task<IReadOnlyList<PaymentMethodDto>> PaymentMethodsAsync(bool includeInactive, CancellationToken ct = default) =>
        (await db.PaymentMethods.AsNoTracking().Where(m => includeInactive || m.IsActive).OrderBy(m => m.SortOrder).ThenBy(m => m.Id).ToListAsync(ct))
            .Select(ToDto).ToList();

    public async Task<PaymentMethodDto> CreatePaymentMethodAsync(SavePaymentMethodRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var method = new PaymentMethod();
        Apply(method, request);
        db.PaymentMethods.Add(method);
        await db.SaveChangesAsync(ct);
        return ToDto(method);
    }

    public async Task<PaymentMethodDto> UpdatePaymentMethodAsync(int id, SavePaymentMethodRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var method = await db.PaymentMethods.FindAsync([id], ct) ?? throw NotFound("payment_method_not_found", id);
        if (method.Code == PaymentMethodCodes.Cash && !request.IsActive)
        {
            throw new DomainException("built_in_type", "Cash stays in the list (a payment without a method is cash).");
        }

        Apply(method, request);
        await db.SaveChangesAsync(ct);
        return ToDto(method);
    }

    /// <summary>The method of a payment (null: cash); <c>payment_method_not_found</c> for an unknown id (an inactive one is kept).</summary>
    public static async Task<int?> PaymentMethodOfAsync(GymDbContext db, PaymentRequest? payment, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (payment?.PaymentMethodId is not { } id)
        {
            return null;
        }

        return await db.PaymentMethods.AsNoTracking().AnyAsync(m => m.Id == id, ct)
            ? id
            : throw new NotFoundException("payment_method_not_found", $"Payment method {id} does not exist.");
    }

    // Custom fields

    public async Task<IReadOnlyList<CustomFieldDto>> CustomFieldsAsync(CustomFieldEntity? entity, bool includeInactive, CancellationToken ct = default) =>
        (await db.CustomFields.AsNoTracking()
                .Where(d => (entity == null || d.Entity == entity) && (includeInactive || d.IsActive))
                .OrderBy(d => d.Entity).ThenBy(d => d.SortOrder).ThenBy(d => d.Id)
                .ToListAsync(ct))
            .Select(ToDto).ToList();

    public async Task<CustomFieldDto> CreateCustomFieldAsync(SaveCustomFieldRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var field = new CustomFieldDefinition { Entity = Guard.Defined(request.Entity, "Entity") };
        Apply(field, request);
        db.CustomFields.Add(field);
        await db.SaveChangesAsync(ct);
        return ToDto(field);
    }

    public async Task<CustomFieldDto> UpdateCustomFieldAsync(int id, SaveCustomFieldRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var field = await db.CustomFields.FindAsync([id], ct) ?? throw NotFound("custom_field_not_found", id);
        if (request.Entity != field.Entity)
        {
            throw new DomainException("invalid_custom_field", "A field of members cannot become a field of staff (or the other way): add a new one.");
        }

        Apply(field, request);
        await db.SaveChangesAsync(ct);
        return ToDto(field);
    }

    /// <summary>A staff member's custom field values (server only).</summary>
    public async Task<IReadOnlyList<CustomFieldValueDto>> StaffFieldsAsync(int staffId, CancellationToken ct = default)
    {
        if (!await db.Staff.AnyAsync(s => s.Id == staffId, ct))
        {
            throw new NotFoundException("staff_not_found", $"Staff member {staffId} does not exist.");
        }

        return await CustomFieldValues.OfStaffAsync(db, staffId, ct);
    }

    /// <summary>Sets a staff member's custom field values (a blank value clears it; the others keep theirs).</summary>
    public async Task<IReadOnlyList<CustomFieldValueDto>> SetStaffFieldsAsync(int staffId, IReadOnlyList<CustomFieldValueDto> fields, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(fields);
        await CustomFieldValues.ApplyToStaffAsync(db, staffId, fields, ct);
        return await CustomFieldValues.OfStaffAsync(db, staffId, ct);
    }

    public static PayItemTypeDto ToDto(PayItemType t) => new(t.Id, t.Code, t.Kind, t.NameEn, t.NameAr, t.SortOrder, t.IsActive);

    public static LeaveTypeDto ToDto(LeaveTypeEntry t) => new(t.Id, t.Code, t.NameEn, t.NameAr, t.Paid, t.FromAnnualBalance, t.SortOrder, t.IsActive, t.BuiltIn);

    public static PaymentMethodDto ToDto(PaymentMethod m) => new(m.Id, m.Code, m.NameEn, m.NameAr, m.SortOrder, m.IsActive);

    public static CustomFieldDto ToDto(CustomFieldDefinition d) =>
        new(d.Id, d.Entity, d.LabelEn, d.LabelAr, d.Kind, OptionsOf(d), d.SortOrder, d.IsActive);

    /// <summary>The options of a choice field (none for the other kinds).</summary>
    public static IReadOnlyList<CustomFieldOptionDto> OptionsOf(CustomFieldDefinition d)
    {
        ArgumentNullException.ThrowIfNull(d);
        if (d.Kind != CustomFieldKind.Choice || string.IsNullOrEmpty(d.Options))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<CustomFieldOptionDto>>(d.Options, GymJson.Options) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void Apply(PayItemType type, SavePayItemTypeRequest request)
    {
        type.NameEn = Guard.Required(request.NameEn, "Name (English)", PayItemType.NameMaxLength);
        type.NameAr = Guard.Required(request.NameAr, "Name (Arabic)", PayItemType.NameMaxLength);
        type.SortOrder = request.SortOrder;
        type.IsActive = request.IsActive;
    }

    private static void Apply(LeaveTypeEntry type, SaveLeaveTypeRequest request)
    {
        type.NameEn = Guard.Required(request.NameEn, "Name (English)", LeaveTypeEntry.NameMaxLength);
        type.NameAr = Guard.Required(request.NameAr, "Name (Arabic)", LeaveTypeEntry.NameMaxLength);
        type.SortOrder = request.SortOrder;
        type.IsActive = request.IsActive;
    }

    private static void Apply(PaymentMethod method, SavePaymentMethodRequest request)
    {
        method.NameEn = Guard.Required(request.NameEn, "Name (English)", PaymentMethod.NameMaxLength);
        method.NameAr = Guard.Required(request.NameAr, "Name (Arabic)", PaymentMethod.NameMaxLength);
        method.SortOrder = request.SortOrder;
        method.IsActive = request.IsActive;
    }

    private static void Apply(CustomFieldDefinition field, SaveCustomFieldRequest request)
    {
        field.LabelEn = Guard.Required(request.LabelEn, "Label (English)", CustomFieldDefinition.LabelMaxLength);
        field.LabelAr = Guard.Required(request.LabelAr, "Label (Arabic)", CustomFieldDefinition.LabelMaxLength);
        field.Kind = Guard.Defined(request.Kind, "Kind");
        field.SortOrder = request.SortOrder;
        field.IsActive = request.IsActive;
        if (field.Kind != CustomFieldKind.Choice)
        {
            field.Options = null;
            return;
        }

        var given = request.Options ?? [];
        if (given.Count == 0 || given.Count > CustomFieldDefinition.MaxOptions)
        {
            throw new DomainException("invalid_custom_field", $"A choice field needs 1 to {CustomFieldDefinition.MaxOptions} options.");
        }

        var keys = new HashSet<string>(StringComparer.Ordinal);
        var options = new List<CustomFieldOptionDto>();
        var next = 1;
        foreach (var option in given)
        {
            var key = option.Key?.Trim();
            if (string.IsNullOrEmpty(key))
            {
                do
                {
                    key = "o" + next++.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                while (keys.Contains(key) || given.Any(o => o.Key?.Trim() == key));
            }

            if (key.Length > 32 || !keys.Add(key))
            {
                throw new DomainException("invalid_custom_field", "Each option needs its own key (up to 32 characters).");
            }

            options.Add(new CustomFieldOptionDto(
                key,
                Guard.Required(option.LabelEn, "Option (English)", CustomFieldDefinition.LabelMaxLength),
                Guard.Required(option.LabelAr, "Option (Arabic)", CustomFieldDefinition.LabelMaxLength)));
        }

        field.Options = JsonSerializer.Serialize(options, GymJson.Options);
        if (field.Options.Length > CustomFieldDefinition.OptionsMaxLength)
        {
            throw new DomainException("invalid_custom_field", "The options are too long.");
        }
    }

    private static NotFoundException NotFound(string code, int id) => new(code, $"No such item ({id}).");
}
