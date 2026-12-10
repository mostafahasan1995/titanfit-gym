using Gym.Admin.Pages;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;

namespace Gym.Admin.Logic;

/// <summary>The four lists of the Lists page (H2).</summary>
public enum ListTab
{
    /// <summary>Types of allowances and bonuses (pay item types of the kind Allowance).</summary>
    Allowances,

    /// <summary>Types of deductions (pay item types of the kind Deduction).</summary>
    Deductions,

    LeaveTypes,
    PaymentMethods,
}

/// <summary>
/// A row of a list: names, built-in (has a code), active, whether it may be switched off (not the built-in leave types and
/// not cash), and for a leave type paid / from the annual balance.
/// </summary>
public sealed record ListEntry(
    int Id,
    string NameEn,
    string NameAr,
    bool IsBuiltIn,
    bool IsActive,
    bool CanDeactivate,
    int SortOrder,
    bool? Paid = null,
    bool? FromAnnualBalance = null);

/// <summary>The Lists page's logic: the rows of each list, the form checks and the save requests.</summary>
public static class ListsLogic
{
    public static IReadOnlyList<ListEntry> Entries(
        ListTab tab, IReadOnlyList<PayItemTypeDto> payTypes, IReadOnlyList<LeaveTypeDto> leaveTypes, IReadOnlyList<PaymentMethodDto> methods)
    {
        ArgumentNullException.ThrowIfNull(payTypes);
        ArgumentNullException.ThrowIfNull(leaveTypes);
        ArgumentNullException.ThrowIfNull(methods);
        return tab switch
        {
            ListTab.Allowances or ListTab.Deductions => payTypes
                .Where(t => t.Kind == KindOf(tab))
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
                .Select(t => new ListEntry(t.Id, t.NameEn, t.NameAr, t.IsBuiltIn, t.IsActive, true, t.SortOrder))
                .ToList(),
            ListTab.LeaveTypes => leaveTypes
                .OrderBy(t => t.SortOrder).ThenBy(t => t.Id)
                .Select(t => new ListEntry(t.Id, t.NameEn, t.NameAr, t.IsBuiltIn, t.IsActive, !t.IsBuiltIn, t.SortOrder, t.Paid, t.FromAnnualBalance))
                .ToList(),
            _ => methods
                .OrderBy(m => m.SortOrder).ThenBy(m => m.Id)
                .Select(m => new ListEntry(m.Id, m.NameEn, m.NameAr, m.IsBuiltIn, m.IsActive, !m.IsCash, m.SortOrder))
                .ToList(),
        };
    }

    /// <summary>The kind of pay item a tab lists (deductions for the deductions tab, allowances otherwise).</summary>
    public static PayItemKind KindOf(ListTab tab) => tab == ListTab.Deductions ? PayItemKind.Deduction : PayItemKind.Allowance;

    /// <summary>The name in the language, and the other language's name for the caption.</summary>
    public static string Name(ListEntry entry, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return HrFormat.Name(entry.NameEn, entry.NameAr, language);
    }

    public static string OtherName(ListEntry entry, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return language == AppLanguage.Arabic ? entry.NameEn : entry.NameAr;
    }

    /// <summary>The order of a new row: after the last one.</summary>
    public static int NextSortOrder(IEnumerable<ListEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries.Select(e => e.SortOrder).DefaultIfEmpty(0).Max() + 1;
    }

    /// <summary>"3 active · 1 off".</summary>
    public static string CountText(IReadOnlyList<ListEntry> entries, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return ListsText.CountText.Format(language, NumberText.Format(entries.Count(e => e.IsActive)), NumberText.Format(entries.Count(e => !e.IsActive)));
    }

    public sealed record NamesResult(string? En, string? Ar, LocalText? EnError, LocalText? ArError)
    {
        public bool IsValid => En is not null && Ar is not null;
    }

    /// <summary>Both names are needed (trimmed).</summary>
    public static NamesResult Names(string? nameEn, string? nameAr)
    {
        var (en, enError) = FormChecks.Required(nameEn);
        var (ar, arError) = FormChecks.Required(nameAr);
        return new NamesResult(en, ar, enError, arError);
    }

    /// <summary>A pay item type of the tab's kind; the order and the active flag are kept from <paramref name="current"/>.</summary>
    public static SavePayItemTypeRequest PayItemType(ListTab tab, string nameEn, string nameAr, ListEntry? current, int nextSortOrder, bool? isActive = null) =>
        new(KindOf(tab), nameEn, nameAr, current?.SortOrder ?? nextSortOrder, isActive ?? current?.IsActive ?? true);

    /// <summary>A leave type (a built-in one keeps its flags: pass them unchanged).</summary>
    public static SaveLeaveTypeRequest LeaveType(
        string nameEn, string nameAr, bool paid, bool fromAnnualBalance, ListEntry? current, int nextSortOrder, bool? isActive = null) =>
        new(nameEn, nameAr, paid, fromAnnualBalance, current?.SortOrder ?? nextSortOrder, isActive ?? current?.IsActive ?? true);

    public static SavePaymentMethodRequest PaymentMethod(string nameEn, string nameAr, ListEntry? current, int nextSortOrder, bool? isActive = null) =>
        new(nameEn, nameAr, current?.SortOrder ?? nextSortOrder, isActive ?? current?.IsActive ?? true);

    /// <summary>The choices of a payment method picker: the active methods (and the current one even when switched off), cash first.</summary>
    public static IReadOnlyList<PaymentMethodDto> PickerMethods(IReadOnlyList<PaymentMethodDto> methods, int? current = null)
    {
        ArgumentNullException.ThrowIfNull(methods);
        return methods
            .Where(m => m.IsActive || m.Id == current)
            .OrderBy(m => m.IsCash ? 0 : 1).ThenBy(m => m.SortOrder).ThenBy(m => m.Id)
            .ToList();
    }

    /// <summary>The method an expense is shown with: its own, else cash (a payment without a method is cash).</summary>
    public static PaymentMethodDto? MethodOf(IReadOnlyList<PaymentMethodDto> methods, int? id)
    {
        ArgumentNullException.ThrowIfNull(methods);
        return id is { } value ? methods.FirstOrDefault(m => m.Id == value) : methods.FirstOrDefault(m => m.IsCash);
    }
}
