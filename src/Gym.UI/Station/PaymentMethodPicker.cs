using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Gym.Contracts;

namespace Gym.UI.Station;

/// <summary>The strings of the payment method picker (H2 stage 2, the stations).</summary>
public static class PaymentMethodText
{
    public static LocalText PaymentMethod { get; } = new("Payment method", "طريقة الدفع");
}

/// <summary>
/// Which payment methods a station offers where money is taken (H2, the manager's list in Admin > Lists): the active ones,
/// cash first, then in the manager's order. A payment without a method is cash, so cash is sent as no method.
/// </summary>
public static class PaymentMethods
{
    public static IReadOnlyList<PaymentMethodDto> Offered(IEnumerable<PaymentMethodDto> all)
    {
        ArgumentNullException.ThrowIfNull(all);
        return all.Where(m => m.IsActive).OrderBy(m => m.IsCash ? 0 : 1).ThenBy(m => m.SortOrder).ThenBy(m => m.Id).ToList();
    }

    public static string Name(PaymentMethodDto method, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(method);
        return language == AppLanguage.Arabic && !string.IsNullOrWhiteSpace(method.NameAr) ? method.NameAr : method.NameEn;
    }

    /// <summary>The id to send with the payment: null for cash (or nothing chosen).</summary>
    public static int? IdToSend(PaymentMethodDto? method) => method is null || method.IsCash ? null : method.Id;

    /// <summary>The name of a recorded payment's method; cash when it has none or the method is unknown.</summary>
    public static string NameOf(int? methodId, IEnumerable<PaymentMethodDto> all, AppLanguage language)
    {
        ArgumentNullException.ThrowIfNull(all);
        var method = methodId is { } id ? all.FirstOrDefault(m => m.Id == id) : all.FirstOrDefault(m => m.IsCash);
        return method is null ? "" : Name(method, language);
    }
}

/// <summary>
/// The payment method where money is taken (Reception: new member, renewal, private training; Cafeteria: checkout): a row
/// of chips, or a drop-down where room is short (<see cref="UseDropDown"/>). Cash is chosen at first; with only cash in
/// the list the picker hides itself. <see cref="MethodChanged"/> tells the page.
/// </summary>
public sealed class PaymentMethodPicker : UserControl
{
    private readonly string group = "PaymentMethod" + Guid.NewGuid().ToString("N");
    private IReadOnlyList<PaymentMethodDto> methods = [];
    private PaymentMethodDto? selected;
    private bool filling;

    public PaymentMethodPicker()
    {
        Focusable = false;
        Visibility = Visibility.Collapsed;
    }

    public event EventHandler? MethodChanged;

    /// <summary>A drop-down instead of the chips (the Cafeteria's order panel).</summary>
    public bool UseDropDown { get; set; }

    /// <summary>A lower drop-down than the usual 48 px (a row with little room); NaN keeps the style's.</summary>
    public double DropDownHeight { get; set; } = double.NaN;

    /// <summary>The methods offered.</summary>
    public IReadOnlyList<PaymentMethodDto> Methods => methods;

    /// <summary>The chosen method (cash at first).</summary>
    public PaymentMethodDto? Selected => selected;

    /// <summary>True when cash is chosen (or nothing else is offered).</summary>
    public bool IsCash => selected is null || selected.IsCash;

    /// <summary>The id to send with the payment (null for cash).</summary>
    public int? MethodId => PaymentMethods.IdToSend(selected);

    /// <summary>Loads the methods the station offers (from its copy, also offline); keeps the choice when it is still offered.</summary>
    public async Task LoadAsync(Gym.Client.IGymApi api, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(api);
        Show(PaymentMethods.Offered(await api.GetPaymentMethodsAsync(ct: ct).ConfigureAwait(true)));
    }

    /// <summary>Shows these methods (in the order given).</summary>
    public void Show(IReadOnlyList<PaymentMethodDto> offered)
    {
        ArgumentNullException.ThrowIfNull(offered);
        methods = offered;
        selected = methods.FirstOrDefault(m => m.Id == selected?.Id) ?? methods.FirstOrDefault(m => m.IsCash) ?? methods.FirstOrDefault();
        Build();
    }

    /// <summary>Back to cash (a new order, a new member).</summary>
    public void Reset()
    {
        var cash = methods.FirstOrDefault(m => m.IsCash) ?? methods.FirstOrDefault();
        if (cash?.Id != selected?.Id)
        {
            selected = cash;
            Build();
            MethodChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Chooses a method by its position in the list (smoke screenshots).</summary>
    public void Choose(int index)
    {
        if (index >= 0 && index < methods.Count && methods[index].Id != selected?.Id)
        {
            selected = methods[index];
            Build();
            MethodChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>After the language switch.</summary>
    public void ApplyLanguage() => Build();

    private void Build()
    {
        var language = UiLanguage.Current;
        Visibility = methods.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        filling = true;
        if (UseDropDown)
        {
            var box = new ComboBox { MinWidth = 140 };
            if (!double.IsNaN(DropDownHeight))
            {
                box.MinHeight = DropDownHeight;
                box.Height = DropDownHeight;
                box.FontSize = 14;
            }

            AutomationProperties.SetName(box, PaymentMethodText.PaymentMethod.For(language));
            foreach (var method in methods)
            {
                box.Items.Add(new ComboBoxItem { Content = PaymentMethods.Name(method, language), Tag = method });
            }

            box.SelectedItem = box.Items.OfType<ComboBoxItem>().FirstOrDefault(i => ReferenceEquals(i.Tag, selected));
            box.SelectionChanged += (_, _) =>
            {
                if (!filling && box.SelectedItem is ComboBoxItem { Tag: PaymentMethodDto method })
                {
                    selected = method;
                    MethodChanged?.Invoke(this, EventArgs.Empty);
                }
            };
            Content = box;
        }
        else
        {
            var chips = new WrapPanel();
            AutomationProperties.SetName(chips, PaymentMethodText.PaymentMethod.For(language));
            foreach (var method in methods)
            {
                var chip = new RadioButton
                {
                    Content = PaymentMethods.Name(method, language),
                    GroupName = group,
                    Margin = new Thickness(0, 0, 6, 6),
                    IsChecked = ReferenceEquals(method, selected),
                    Tag = method,
                };
                chip.SetResourceReference(StyleProperty, "Lang.Toggle");
                chip.Checked += (_, _) =>
                {
                    if (!filling)
                    {
                        selected = method;
                        MethodChanged?.Invoke(this, EventArgs.Empty);
                    }
                };
                chips.Children.Add(chip);
            }

            Content = chips;
        }

        filling = false;
    }
}
