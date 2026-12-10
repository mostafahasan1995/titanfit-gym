using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Gym.Admin.Controls;
using Gym.Admin.Logic;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>The H2 settings: the gym name and the week's first day (the weekly report).</summary>
public static class SettingsH2Text
{
    public static LocalText GymName { get; } = new("Gym name", "اسم النادي");

    public static LocalText GymNameHint { get; } = new(
        "Shown to the station PCs when they look for the server, and in the documents.",
        "يظهر لأجهزة المحطات عند البحث عن الخادم، وفي الوثائق.");

    public static LocalText WeekStartsOn { get; } = new("The week starts on", "يبدأ الأسبوع يوم");

    public static LocalText WeekStartsOnHint { get; } = new(
        "The first day of the weekly report's week (7 days from it).", "أول يوم في أسبوع التقرير الأسبوعي (7 أيام ابتداءً منه).");
}

public static class SettingsText
{
    public static LocalText TabCurrency { get; } = new("Currency & rate", "العملة وسعر الصرف");

    public static LocalText TabRules { get; } = new("Gym rules", "قواعد النادي");

    public static LocalText TabSystem { get; } = new("Server & backup", "الخادم والنسخ الاحتياطي");

    public static LocalText RulesTitle { get; } = new("Gym rules", "قواعد النادي");

    public static LocalText RulesText { get; } = new(
        "Used by every PC: reception, the cafeteria and this app. Changes apply at once.",
        "تُستخدم في كل الأجهزة: الاستقبال والكافتيريا وهذا البرنامج. تُطبَّق التغييرات فورًا.");

    public static LocalText ExpiringDays { get; } = new("Expiring-soon warning (days)", "التنبيه بقرب الانتهاء (بالأيام)");

    public static LocalText ExpiringDaysHint { get; } = new(
        "A member shows as expiring this many days before the end date (0 to 60).",
        "يظهر المشترك كمنتهٍ قريبًا قبل تاريخ الانتهاء بهذا العدد من الأيام (من 0 إلى 60).");

    public static LocalText PrivateFee { get; } = new("Private training, monthly fee (US dollars)", "رسم التدريب الخاص الشهري (بالدولار)");

    public static LocalText PrivateFeeSyp { get; } = new("Private training, monthly fee (Syrian pounds)", "رسم التدريب الخاص الشهري (بالليرة السورية)");

    public static LocalText RoundingStep { get; } = new("Rounding of Syrian pound amounts (pounds)", "تقريب المبالغ بالليرة السورية (بالليرة)");

    public static LocalText RoundingStepHint { get; } = new(
        "Dollar amounts turned into pounds are rounded to the nearest multiple of this number. 1 = whole pounds; 500 rounds to the nearest 500.",
        "تُقرَّب المبالغ المحوّلة من الدولار إلى الليرة إلى أقرب مضاعف لهذا الرقم. 1 = ليرة كاملة؛ 500 تقرّب إلى أقرب 500.");

    public static LocalText PrivateFeeHint { get; } = new(
        "A private trainer pays months × this fee for the training service. The fee is saved with each payment.",
        "يدفع المدرب الخاص عدد الأشهر × هذا الرسم لخدمة التدريب. يُحفظ الرسم مع كل دفعة.");

    public static LocalText Example { get; } = new(
        "With these values: a member whose subscription ends in {0} shows as expiring, and 3 months of private training cost {1}.",
        "بهذه القيم: المشترك الذي ينتهي اشتراكه خلال {0} يظهر كمنتهٍ قريبًا، و3 أشهر من التدريب الخاص تكلّف {1}.");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText ExampleRate { get; } = new("(pounds at today's rate, $1 = {0})", "(الليرة بسعر اليوم، 1 دولار = {0})");

    public static LocalText Undo { get; } = new("Undo changes", "تراجع عن التغييرات");

    public static LocalText ServerTitle { get; } = new("Server", "الخادم");

    public static LocalText ServerVersion { get; } = new("Server version", "إصدار الخادم");

    public static LocalText ServerAddress { get; } = new("Address", "العنوان");

    public static LocalText ThisPc { get; } = new("This PC", "هذا الجهاز");

    public static LocalText SignedIn { get; } = new("Signed in as", "مسجّل الدخول باسم");

    public static LocalText BackupTitle { get; } = new("Daily backup", "النسخ الاحتياطي اليومي");

    public static LocalText BackupWhen { get; } = new("Runs", "الموعد");

    public static LocalText BackupDaily { get; } = new("Every day at {0} · keeps the last {1}", "كل يوم الساعة {0} · يحتفظ بآخر {1} نسخة");

    public static LocalText BackupFolder { get; } = new("Folder", "المجلد");

    public static LocalText BackupLast { get; } = new("Last backup", "آخر نسخة");

    public static LocalText BackupNone { get; } = new("None yet", "لا يوجد بعد");

    public static LocalText BackupHint { get; } = new("Change the folder, time and how many to keep on the Backups page.", "يمكن تغيير المجلد والموعد وعدد النسخ من صفحة النسخ الاحتياطي.");

    public static LocalText BackupOk { get; } = new("Up to date", "محدّث");

    public static LocalText BackupAttention { get; } = new("Needs attention", "يحتاج إلى متابعة");

    /// <summary>A plan in the conversion preview: {0} = "3 months".</summary>
    public static LocalText PlanRow { get; } = new("Plan · {0}", "خطة · {0}");

    public static LocalText FeeRow { get; } = new("Private training, monthly fee", "رسم التدريب الخاص الشهري");

    /// <summary>{0} = the number of plans, {1} = the number of cafeteria items.</summary>
    public static LocalText SwitchCounts { get; } = new(
        "Converted: {0} plans, the private training fee and {1} cafeteria items.",
        "سيُحوَّل: {0} خطط، ورسم التدريب الخاص، و{1} صنفًا من الكافتيريا.");
}

/// <summary>The currency part of the Settings page: the input currency, today's exchange rate and its history.</summary>
public static class CurrencyText
{
    public static LocalText InputTitle { get; } = new("Prices are in", "الأسعار بعملة");

    public static LocalText SypTitle { get; } = new("Prices in Syrian pounds", "الأسعار بالليرة السورية");

    public static LocalText ModeSyp { get; } = new("Syrian pounds", "الليرة السورية");

    public static LocalText ModeUsd { get; } = new("US dollars", "الدولار الأمريكي");

    public static LocalText ModeSypText { get; } = new(
        "Prices, payments, receipts and reports are in Syrian pounds only. No exchange rate is needed and no dollars are shown.",
        "الأسعار والدفعات والإيصالات والتقارير بالليرة السورية فقط. لا حاجة إلى سعر صرف ولا تظهر أي مبالغ بالدولار.");

    /// <summary>{0} = the date and time, {1} = who, {2} = the rate ("11,500 SYP").</summary>
    public static LocalText LastChangeToSyp { get; } = new(
        "Changed to Syrian pounds on {0} by {1}, at $1 = {2}.",
        "حُوّلت إلى الليرة السورية في {0} بواسطة {1}، بسعر 1 دولار = {2}.");

    /// <summary>{0} = the date and time, {1} = who, {2} = the rate.</summary>
    public static LocalText LastChangeToUsd { get; } = new(
        "Changed to US dollars on {0} by {1}, at $1 = {2}.",
        "حُوّلت إلى الدولار الأمريكي في {0} بواسطة {1}، بسعر 1 دولار = {2}.");

    public static LocalText TodayTitle { get; } = new("Today's exchange rate", "سعر صرف اليوم");

    public static LocalText PerDollar { get; } = new("for $1", "لكل 1 دولار");

    /// <summary>{0} = the time, {1} = who entered it.</summary>
    public static LocalText StateToday { get; } = new("Entered today at {0} by {1}.", "أُدخل اليوم الساعة {0} بواسطة {1}.");

    /// <summary>{0} = the time, {1} = who kept it.</summary>
    public static LocalText StateKept { get; } = new("Kept today at {0} by {1} (the same rate as before).", "أُبقي عليه اليوم الساعة {0} بواسطة {1} (السعر السابق نفسه).");

    /// <summary>{0} = the day of the last rate.</summary>
    public static LocalText StateStale { get; } = new(
        "Not entered today: the last rate, from {0}, is used. Enter today's rate below, or keep the same rate.",
        "لم يُدخَل سعر اليوم: يُستخدم آخر سعر، من {0}. أدخل سعر اليوم في الأسفل، أو أبقِ السعر نفسه.");

    public static LocalText StateNone { get; } = new(
        "No rate yet. Amounts in Syrian pounds are hidden on every PC and only US dollars can be taken until a rate is entered.",
        "لا يوجد سعر بعد. المبالغ بالليرة السورية مخفية في كل الأجهزة ويُقبض بالدولار فقط حتى يُدخَل سعر.");

    public static LocalText PillToday { get; } = new("Today", "اليوم");

    public static LocalText PillKept { get; } = new("Kept today", "أُبقي اليوم");

    public static LocalText PillStale { get; } = new("Old rate", "سعر قديم");

    public static LocalText PillNone { get; } = new("No rate", "لا يوجد سعر");

    public static LocalText NewRate { get; } = new("Syrian pounds for $1", "عدد الليرات السورية لكل 1 دولار");

    public static LocalText SaveRate { get; } = new("Save today's rate", "حفظ سعر اليوم");

    public static LocalText KeepRate { get; } = new("Keep same rate", "إبقاء السعر نفسه");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText RateSaved { get; } = new("Today's rate saved: $1 = {0}", "تم حفظ سعر اليوم: 1 دولار = {0}");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText RateKept { get; } = new("The same rate is kept for today: $1 = {0}", "تم الإبقاء على السعر نفسه لليوم: 1 دولار = {0}");

    /// <summary>{0} = a dollar amount, {1} = the pounds, {2} = the rounding step in pounds.</summary>
    public static LocalText Example { get; } = new(
        "Example: {0} = {1}. Amounts in pounds are rounded to the nearest {2} (Gym rules).",
        "مثال: {0} = {1}. تُقرَّب المبالغ بالليرة إلى أقرب {2} (قواعد النادي).");

    public static LocalText ExampleNone { get; } = new(
        "Type a rate to see what a $20.00 payment is in Syrian pounds.",
        "اكتب سعرًا لترى ما يعادل دفعة بقيمة 20.00 دولار بالليرة السورية.");

    public static LocalText HistoryTitle { get; } = new("Rate history", "سجل الأسعار");

    /// <summary>{0} = the number of entries, {1} = the days.</summary>
    public static LocalText HistoryCount { get; } = new("{0} entries in the last {1} days, newest first", "عدد الإدخالات في آخر {1} يومًا: {0}، الأحدث أولًا");

    public static LocalText ChangesTitle { get; } = new("Currency changes", "تغييرات العملة");

    public static LocalText ChangesCount { get; } = new(
        "Past payments, sales and shifts keep the currency they were recorded in.",
        "الدفعات والمبيعات والورديات السابقة تبقى بالعملة التي سُجّلت بها.");

    public static LocalText ColumnDate { get; } = new("Date", "التاريخ");

    public static LocalText ColumnRate { get; } = new("Rate for $1", "السعر لكل 1 دولار");

    public static LocalText ColumnBy { get; } = new("Entered by", "أدخله");

    public static LocalText ColumnTime { get; } = new("Time", "الوقت");

    public static LocalText ColumnChange { get; } = new("Change", "التغيير");

    public static LocalText Kept { get; } = new("Kept (same rate)", "أُبقي عليه (السعر نفسه)");

    public static LocalText ToSyp { get; } = new("$ → Syrian pounds", "$ ← ليرة سورية");

    public static LocalText ToUsd { get; } = new("Syrian pounds → $", "ليرة سورية ← $");

    /// <summary>{0} = the pounds for 1 dollar.</summary>
    public static LocalText ChangeRate { get; } = new("at $1 = {0}", "بسعر 1 دولار = {0}");

    public static LocalText NoHistory { get; } = new("No rates yet", "لا توجد أسعار بعد");

    public static LocalText NoHistoryText { get; } = new("Today's rate appears here once it is saved.", "يظهر سعر اليوم هنا بعد حفظه.");

    public static LocalText NoChanges { get; } = new("No currency changes", "لا توجد تغييرات في العملة");

    public static LocalText NoChangesText { get; } = new(
        "The prices have always been in this currency.", "الأسعار بهذه العملة منذ البداية.");

    public static LocalText SwitchToSypTitle { get; } = new("Switch the prices to Syrian pounds?", "تحويل الأسعار إلى الليرة السورية؟");

    public static LocalText SwitchToUsdTitle { get; } = new("Switch the prices to US dollars?", "تحويل الأسعار إلى الدولار الأمريكي؟");

    /// <summary>{0} = the rate ("11,500 SYP"), {1} = the day it was entered, {2} = the rounding step.</summary>
    public static LocalText SwitchToSypText { get; } = new(
        "Every price becomes Syrian pounds at the last rate, $1 = {0} (entered on {1}), rounded to the nearest {2}. From then on no exchange rate is needed and no dollars are shown.",
        "يُحوَّل كل سعر إلى الليرة السورية بآخر سعر، 1 دولار = {0} (أُدخل في {1})، مع التقريب إلى أقرب {2}. بعد ذلك لا حاجة إلى سعر صرف ولا تظهر أي مبالغ بالدولار.");

    public static LocalText SwitchToSypNoRateText { get; } = new(
        "Every price becomes Syrian pounds. There is no exchange rate yet: type the rate to convert at.",
        "يُحوَّل كل سعر إلى الليرة السورية. لا يوجد سعر صرف بعد: اكتب السعر الذي يُحوَّل به.");

    public static LocalText SwitchToUsdText { get; } = new(
        "Every price becomes US dollars at today's rate (rounded to cents). Type today's rate: it is saved as today's exchange rate.",
        "يُحوَّل كل سعر إلى الدولار الأمريكي بسعر اليوم (مع التقريب إلى السنت). اكتب سعر اليوم: يُحفظ كسعر صرف اليوم.");

    public static LocalText SwitchKeepsHistory { get; } = new(
        "Payments, sales and shifts already recorded stay exactly as they are. Reports and the dashboard show their totals in the new currency.",
        "الدفعات والمبيعات والورديات المسجّلة تبقى كما هي تمامًا. تعرض التقارير ولوحة التحكم مجاميعها بالعملة الجديدة.");

    public static LocalText SwitchRate { get; } = new("Exchange rate: Syrian pounds for $1", "سعر الصرف: عدد الليرات السورية لكل 1 دولار");

    public static LocalText PreviewWhat { get; } = new("Price", "السعر");

    public static LocalText PreviewBefore { get; } = new("Now", "الآن");

    public static LocalText PreviewAfter { get; } = new("After", "بعد التحويل");

    public static LocalText SwitchConfirm { get; } = new("Convert the prices", "تحويل الأسعار");

    public static LocalText SwitchedToSyp { get; } = new("The prices are now in Syrian pounds.", "أصبحت الأسعار بالليرة السورية.");

    public static LocalText SwitchedToUsd { get; } = new("The prices are now in US dollars.", "أصبحت الأسعار بالدولار الأمريكي.");
}

/// <summary>The three parts of the Settings page.</summary>
public enum SettingsSection
{
    Currency,
    Rules,
    System,
}

/// <summary>
/// Settings: the input currency, today's exchange rate (enter or keep) with its history; the gym rules (expiring-soon
/// threshold, private training fee, rounding step); the server, this PC and the backup summary.
/// </summary>
public partial class SettingsPage : PageView
{
    /// <summary>How far back the rate history goes.</summary>
    public const int HistoryDays = 90;

    /// <summary>The dollar amount of the worked example.</summary>
    public const decimal ExampleUsd = 20m;

    private SettingsDto? settings;
    private BackupStatusDto? backup;
    private string? version;
    private ExchangeRateStatusDto? status;
    private IReadOnlyList<ExchangeRateDto> history = [];
    private IReadOnlyList<CurrencyChangeDto> changes = [];
    private bool switching;

    public SettingsPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        DaysBox.TextChanged += (_, _) => ShowRulesExample();
        FeeBox.TextChanged += (_, _) => ShowRulesExample();
        StepBox.TextChanged += (_, _) => ShowRulesExample();
        RateBox.TextChanged += (_, _) => ShowRateExample();
    }

    private Currency InputCurrency => settings?.InputCurrency ?? status?.InputCurrency ?? Currency.Usd;

    public override async Task OnShownAsync(CancellationToken cancellationToken)
    {
        settings = await Context.Api.GetSettingsAsync(cancellationToken).ConfigureAwait(true);
        await LoadRatesAsync(cancellationToken).ConfigureAwait(true);
        version = (await Context.Api.GetHealthAsync(cancellationToken).ConfigureAwait(true)).Version;
        try
        {
            backup = await Context.Api.GetBackupStatusAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (GymApiException)
        {
            backup = null;
        }

        FillForm();
        ShowCurrency();
        ShowInfo();
    }

    public override void OnLanguageChanged()
    {
        if (WeekBox.SelectedItem is Choice { Value: DayOfWeek week })
        {
            FillWeekBox(week);
        }

        ShowCurrency();
        ShowInfo();
        ShowRulesExample();
        FeeField.Label = (InputCurrency == Currency.Syp ? SettingsText.PrivateFeeSyp : SettingsText.PrivateFee).For(Context.Language);
        if (DaysField.Error is not null || FeeField.Error is not null || StepField.Error is not null)
        {
            Validate();
        }

        if (RateField.Error is not null)
        {
            RateField.Error = FormChecks.Rate(RateBox.Text).Error?.For(Context.Language);
        }
    }

    // Smoke screenshots

    /// <summary>Smoke screenshots: one part of the page.</summary>
    internal void ShowSectionForSmoke(SettingsSection section) => ShowSection(section);

    /// <summary>Smoke screenshots: an older rate (the Keep button and the banner) or no rate at all.</summary>
    internal async Task ShowRateStateForSmokeAsync(ExchangeRateState state)
    {
        if (Context.Api is SampleGymApi sample)
        {
            sample.SimulateExchangeRate(state);
        }

        ShowSection(SettingsSection.Currency);
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: "Keep same rate" pressed (the history shows the kept entry).</summary>
    internal Task KeepForSmokeAsync()
    {
        ShowSection(SettingsSection.Currency);
        return KeepAsync();
    }

    /// <summary>Smoke screenshots: the conversion preview before a switch (the dialog stays open), with a typed rate.</summary>
    internal async Task OpenSwitchForSmokeAsync(Currency to, string? typedRate = null)
    {
        ShowSection(SettingsSection.Currency);
        var view = await PrepareSwitchAsync(to).ConfigureAwait(true);
        _ = ShowSwitchDialogAsync(view);
        if (typedRate is not null && view.RateBox is { } box)
        {
            box.Text = typedRate;
        }
    }

    /// <summary>Smoke screenshots: the prices switched to <paramref name="to"/> (like confirming the dialog).</summary>
    internal async Task SwitchForSmokeAsync(Currency to)
    {
        if (Context.Api is SampleGymApi sample)
        {
            await sample.SimulateInputCurrencyAsync(to).ConfigureAwait(true);
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background); // the queued live events first
            ExchangeRates.Current.Set(await sample.GetExchangeRateAsync().ConfigureAwait(true));
        }

        ShowSection(SettingsSection.Currency);
        await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
    }

    // Sections

    private void ShowSection(SettingsSection section)
    {
        CurrencyTab.IsChecked = section == SettingsSection.Currency;
        RulesTab.IsChecked = section == SettingsSection.Rules;
        SystemTab.IsChecked = section == SettingsSection.System;
        CurrencySection.Visibility = section == SettingsSection.Currency ? Visibility.Visible : Visibility.Collapsed;
        ModeBar.Visibility = section == SettingsSection.Currency ? Visibility.Visible : Visibility.Collapsed;
        RulesSection.Visibility = section == SettingsSection.Rules ? Visibility.Visible : Visibility.Collapsed;
        SystemSection.Visibility = section == SettingsSection.System ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSectionChecked(object sender, RoutedEventArgs e)
    {
        if (CurrencySection is null || RulesSection is null || SystemSection is null || ModeBar is null)
        {
            return; // still loading the XAML
        }

        ShowSection(
            ReferenceEquals(sender, RulesTab) ? SettingsSection.Rules
            : ReferenceEquals(sender, SystemTab) ? SettingsSection.System
            : SettingsSection.Currency);
    }

    // Currency and exchange rate

    private async Task LoadRatesAsync(CancellationToken cancellationToken)
    {
        status = await Context.Api.GetExchangeRateAsync(cancellationToken).ConfigureAwait(true);
        ExchangeRates.Current.Set(status); // the shell's chip and banner follow at once
        history = await Context.Api.GetExchangeRatesAsync(status.Today.AddDays(-HistoryDays), status.Today, cancellationToken).ConfigureAwait(true);
        changes = await Context.Api.GetCurrencyChangesAsync(cancellationToken).ConfigureAwait(true);
    }

    private void ShowCurrency()
    {
        var language = Context.Language;
        var syp = InputCurrency == Currency.Syp;
        SypModeButton.IsChecked = syp;
        UsdModeButton.IsChecked = !syp;
        ModeText.Text = CurrencyText.ModeSypText.For(language);
        var lastChange = changes.Count == 0
            ? ""
            : BidiText.FixNumbers(
                (changes[0].ToCurrency == Currency.Syp ? CurrencyText.LastChangeToSyp : CurrencyText.LastChangeToUsd).Format(
                    language, DateText.DateAndTime(changes[0].ChangedAt, language), changes[0].ChangedBy, Money.FormatSyp(changes[0].SypPerUsd, language)),
                language);
        LastChangeText.Text = lastChange;
        LastChangeUsdText.Text = lastChange;
        LastChangeText.Visibility = LastChangeUsdText.Visibility = lastChange.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        RateCard.Visibility = syp ? Visibility.Collapsed : Visibility.Visible;
        SypCard.Visibility = syp ? Visibility.Visible : Visibility.Collapsed;
        ShowToday();
        ShowHistory(syp);
    }

    private void ShowToday()
    {
        var language = Context.Language;
        var rate = status?.Rate;
        var state = status?.State ?? ExchangeRateState.None;
        if (rate is not null)
        {
            RateValue.Text = Money.FormatSyp(rate.SypPerUsd, language);
            RatePanel.Visibility = Visibility.Visible;
        }
        else
        {
            RatePanel.Visibility = Visibility.Collapsed;
        }

        var kept = state == ExchangeRateState.Today && rate?.Kept == true;
        (StatePill.Tone, StatePill.Text) = state switch
        {
            ExchangeRateState.Today => (PillTone.Good, (kept ? CurrencyText.PillKept : CurrencyText.PillToday).For(language)),
            ExchangeRateState.Stale => (PillTone.Warning, CurrencyText.PillStale.For(language)),
            _ => (PillTone.Bad, CurrencyText.PillNone.For(language)),
        };
        StateText.Text = BidiText.FixNumbers(
            state switch
            {
                ExchangeRateState.Today when rate is not null => (kept ? CurrencyText.StateKept : CurrencyText.StateToday)
                    .Format(language, DateText.Time(rate.EnteredAt), rate.EnteredBy),
                ExchangeRateState.Stale when rate is not null => CurrencyText.StateStale.Format(language, DateText.ShortDate(rate.Date, language)),
                _ => CurrencyText.StateNone.For(language),
            },
            language);
        StateText.SetResourceReference(TextBlock.ForegroundProperty, state == ExchangeRateState.Today ? "Brush.TextTertiary" : "Brush.Warning");

        // Keeping is offered while today's rate is missing and an older one exists.
        KeepRateButton.Visibility = state == ExchangeRateState.Stale ? Visibility.Visible : Visibility.Collapsed;
        ShowRateExample();
    }

    private void ShowHistory(bool syp)
    {
        var language = Context.Language;
        HistoryTitle.Text = (syp ? CurrencyText.ChangesTitle : CurrencyText.HistoryTitle).For(language);
        if (syp)
        {
            ChangesGrid.ItemsSource = changes.Select(c => new ChangeRow(
                DateText.ShortDate(DateOnly.FromDateTime(c.ChangedAt.ToLocalTime()), language),
                DateText.Time(c.ChangedAt),
                (c.ToCurrency == Currency.Syp ? CurrencyText.ToSyp : CurrencyText.ToUsd).For(language),
                BidiText.FixNumbers(CurrencyText.ChangeRate.Format(language, Money.FormatSyp(c.SypPerUsd, language)), language),
                c.ChangedBy,
                BidiText.HasRtl(c.ChangedBy) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight)).ToList();
            HistoryCount.Text = CurrencyText.ChangesCount.For(language);
            HistoryGrid.Visibility = Visibility.Collapsed;
            ChangesGrid.Visibility = changes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            HistoryEmpty.Visibility = changes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HistoryEmpty.Title = CurrencyText.NoChanges.For(language);
            HistoryEmpty.Text = CurrencyText.NoChangesText.For(language);
            return;
        }

        HistoryGrid.ItemsSource = history.Select(r => new HistoryRow(
            DateText.ShortDate(r.Date, language),
            Money.FormatSyp(r.SypPerUsd, language),
            r.Kept ? CurrencyText.Kept.For(language) : "",
            r.Kept ? Visibility.Visible : Visibility.Collapsed,
            r.EnteredBy,
            BidiText.HasRtl(r.EnteredBy) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
            DateText.Time(r.EnteredAt))).ToList();
        HistoryCount.Text = BidiText.FixNumbers(
            CurrencyText.HistoryCount.Format(language, NumberText.Format(history.Count), NumberText.Format(HistoryDays)), language);
        ChangesGrid.Visibility = Visibility.Collapsed;
        HistoryGrid.Visibility = history.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryEmpty.Visibility = history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryEmpty.Title = CurrencyText.NoHistory.For(language);
        HistoryEmpty.Text = CurrencyText.NoHistoryText.For(language);
    }

    /// <summary>$20.00 in pounds at the typed rate (or the one in use), with the rounding step.</summary>
    private void ShowRateExample()
    {
        var language = Context.Language;
        var typed = FormChecks.Rate(RateBox.Text).Value;
        var rate = typed ?? status?.Rate?.SypPerUsd;
        var step = status?.SypRoundingStep ?? CurrencyRules.DefaultSypRoundingStep;
        ExampleText.Text = rate is { } r
            ? BidiText.FixNumbers(
                CurrencyText.Example.Format(
                    language,
                    Money.Format(ExampleUsd, language),
                    Money.FormatSyp(CurrencyRules.ToSyp(ExampleUsd, r, step), language),
                    Money.FormatSyp(step, language)),
                language)
            : BidiText.FixNumbers(CurrencyText.ExampleNone.For(language), language);
    }

    private async Task SaveRateAsync()
    {
        var language = Context.Language;
        var (rate, error) = FormChecks.Rate(RateBox.Text);
        RateField.Error = error?.For(language);
        if (rate is not { } value)
        {
            return;
        }

        SaveRateButton.IsEnabled = false;
        try
        {
            var saved = await Context.Api.SetExchangeRateAsync(new SetExchangeRateRequest(value)).ConfigureAwait(true);
            RateBox.Text = "";
            RateField.Error = null;
            Context.Ui.Toast(BidiText.FixNumbers(CurrencyText.RateSaved.Format(language, Money.FormatSyp(saved.SypPerUsd, language)), language));
            await LoadRatesAsync(CancellationToken.None).ConfigureAwait(true);
            ShowCurrency();
        }
#pragma warning disable CA1031 // Show any failure as a toast; the form keeps what was typed.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(AdminErrors.Describe(ex, language), ToastKind.Error);
        }
        finally
        {
            SaveRateButton.IsEnabled = true;
        }
    }

    private async Task KeepAsync()
    {
        var language = Context.Language;
        KeepRateButton.IsEnabled = false;
        try
        {
            var kept = await Context.Api.KeepExchangeRateAsync().ConfigureAwait(true);
            Context.Ui.Toast(BidiText.FixNumbers(CurrencyText.RateKept.Format(language, Money.FormatSyp(kept.SypPerUsd, language)), language));
            await LoadRatesAsync(CancellationToken.None).ConfigureAwait(true);
            ShowCurrency();
        }
#pragma warning disable CA1031 // Show any failure as a toast.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(AdminErrors.Describe(ex, language), ToastKind.Error);
        }
        finally
        {
            KeepRateButton.IsEnabled = true;
        }
    }

    private async void OnSaveRateClick(object sender, RoutedEventArgs e) => await SaveRateAsync().ConfigureAwait(true);

    private async void OnKeepRateClick(object sender, RoutedEventArgs e) => await KeepAsync().ConfigureAwait(true);

    private async void OnRateKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await SaveRateAsync().ConfigureAwait(true);
        }
    }

    // Switching the input currency

    private async void OnModeClick(object sender, RoutedEventArgs e)
    {
        var to = ReferenceEquals(sender, SypModeButton) ? Currency.Syp : Currency.Usd;
        ShowCurrency(); // the toggles show the saved currency until the switch is confirmed
        if (to == InputCurrency || switching)
        {
            return;
        }

        switching = true;
        try
        {
            var view = await PrepareSwitchAsync(to).ConfigureAwait(true);
            await ShowSwitchDialogAsync(view).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Loading the prices failed: show it; nothing changed.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(AdminErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
        finally
        {
            switching = false;
        }
    }

    /// <summary>Loads every price that is converted and builds the preview for the dialog.</summary>
    private async Task<CurrencySwitchView> PrepareSwitchAsync(Currency to)
    {
        var plans = await Context.Api.GetPlansAsync(includeInactive: true).ConfigureAwait(true);
        var products = await Context.Api.GetProductsAsync(includeInactive: true).ConfigureAwait(true);
        var current = await Context.Api.GetSettingsAsync().ConfigureAwait(true);
        var rate = await Context.Api.GetExchangeRateAsync().ConfigureAwait(true);
        return new CurrencySwitchView(to, plans, current, products, rate, Context.Language);
    }

    private async Task<bool> ShowSwitchDialogAsync(CurrencySwitchView view)
    {
        var language = Context.Language;
        return await Context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = view.To == Currency.Syp ? CurrencyText.SwitchToSypTitle : CurrencyText.SwitchToUsdTitle,
            Content = view,
            PrimaryText = CurrencyText.SwitchConfirm,
            Width = 620,
            OnPrimary = async () =>
            {
                if (!view.TryGetRate(out var typedRate))
                {
                    return false;
                }

                try
                {
                    var result = await Context.Api.ChangeInputCurrencyAsync(new ChangeCurrencyRequest(view.To, typedRate)).ConfigureAwait(true);
                    var counts = CurrencySwitch.Summary(result.Change.PlansConverted, result.Change.ProductsConverted, language);
                    Context.Ui.Toast(BidiText.FixNumbers(
                        (view.To == Currency.Syp ? CurrencyText.SwitchedToSyp : CurrencyText.SwitchedToUsd).For(language) + " " + counts, language));
                }
                catch (GymApiException ex)
                {
                    Context.Ui.Toast(AdminErrors.Describe(ex, language), ToastKind.Error);
                    return false;
                }

                // Every page and the shell follow the new currency (the shell loads the page on screen again).
                ExchangeRates.Current.Set(await Context.Api.GetExchangeRateAsync().ConfigureAwait(true));
                await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
                return true;
            },
        }).ConfigureAwait(true);
    }

    // Gym rules

    private void FillForm()
    {
        if (settings is not { } s)
        {
            return;
        }

        DaysBox.Text = s.ExpiringSoonDays.ToString(CultureInfo.InvariantCulture);
        FeeBox.Text = Money.FormatAmount(s.InputCurrency, s.PrivateTrainingMonthlyFee);
        StepBox.Text = s.SypRoundingStep.ToString(CultureInfo.InvariantCulture);
        FeeField.Label = (s.InputCurrency == Currency.Syp ? SettingsText.PrivateFeeSyp : SettingsText.PrivateFee).For(Context.Language);
        GymNameBox.Text = s.GymName ?? "";
        FillWeekBox(s.WeekStartsOn ?? DayOfWeek.Saturday);
        DaysField.Error = null;
        FeeField.Error = null;
        StepField.Error = null;
        GymNameField.Error = null;
        ShowRulesExample();
    }

    private void ShowRulesExample()
    {
        var language = Context.Language;
        var currency = InputCurrency;
        var result = SettingsForm.Validate(DaysBox.Text, FeeBox.Text, StepBox.Text, currency);
        if (!result.IsValid)
        {
            RulesExampleText.Text = "";
            return;
        }

        // Three months: in pounds as they are; in dollars with the pounds at today's rate and the typed rounding step.
        var amount = result.PrivateTrainingFee!.Value * 3;
        string price;
        var rate = ExchangeRates.Current.SypPerUsd;
        if (currency == Currency.Syp)
        {
            price = Money.FormatSyp(amount, language);
        }
        else
        {
            var syp = rate is { } r && r > 0 ? CurrencyRules.ToSyp(amount, r, result.SypRoundingStep!.Value) : (decimal?)null;
            price = Money.FormatWithSyp(amount, syp, language);
        }

        var text = SettingsText.Example.Format(language, AdminText.Days(result.ExpiringSoonDays!.Value, language), price);
        if (currency == Currency.Usd && rate is { } shown && shown > 0)
        {
            text += " " + SettingsText.ExampleRate.Format(language, Money.FormatSyp(shown, language));
        }

        RulesExampleText.Text = BidiText.FixNumbers(text, language);
    }

    /// <summary>H2: the seven days (Saturday first) in the language, the chosen one selected.</summary>
    private void FillWeekBox(DayOfWeek selected)
    {
        var language = Context.Language;
        var choices = HrFormat.DaysSaturdayFirst.Select(d => new Choice(d, HrText.DayName(d).For(language))).ToList();
        WeekBox.ItemsSource = choices;
        WeekBox.SelectedItem = choices.FirstOrDefault(c => Equals(c.Value, selected)) ?? choices[0];
    }

    private SettingsForm.Result Validate()
    {
        var language = Context.Language;
        var result = SettingsForm.Validate(DaysBox.Text, FeeBox.Text, StepBox.Text, InputCurrency);
        DaysField.Error = result.DaysError?.For(language);
        FeeField.Error = result.FeeError?.For(language);
        StepField.Error = result.StepError?.For(language);
        return result;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var result = Validate();
        var (gymName, gymNameError) = FormChecks.Required(GymNameBox.Text);
        GymNameField.Error = gymNameError?.For(Context.Language);
        if (!result.IsValid || gymName is null)
        {
            return;
        }

        SaveButton.IsEnabled = false;
        try
        {
            settings = await Context.Api.UpdateSettingsAsync(new SettingsDto(
                result.ExpiringSoonDays!.Value,
                result.PrivateTrainingFee!.Value,
                result.SypRoundingStep!.Value,
                InputCurrency,
                Forms.Selected<DayOfWeek?>(WeekBox),
                gymName)).ConfigureAwait(true);
            FillForm();
            Context.Ui.Toast(CommonText.SettingsSaved);
        }
        catch (GymApiException ex) when (ex.Code == "currency_changed")
        {
            Context.Ui.Toast(AdminErrors.Describe(ex, Context.Language), ToastKind.Warning);
            await OnShownAsync(CancellationToken.None).ConfigureAwait(true);
        }
#pragma warning disable CA1031 // Show any failure as a toast; the form keeps what was typed.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Context.Ui.Toast(AdminErrors.Describe(ex, Context.Language), ToastKind.Error);
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private void OnUndoClick(object sender, RoutedEventArgs e) => FillForm();

    // Server and backup

    private void ShowInfo()
    {
        var language = Context.Language;
        VersionText.Text = version ?? "—";
        AddressText.Text = Context.Api.BaseAddress?.GetLeftPart(UriPartial.Authority) ?? "—";
        BidiText.SetText(StationText, Context.StationName);
        BidiText.SetText(UserText, Context.Session.Staff.FullName);
        if (backup is { } b)
        {
            BackupWhen.Text = SettingsText.BackupDaily.Format(language, b.Time.ToString("HH:mm", CultureInfo.InvariantCulture), NumberText.Format(b.KeepLast));
            BackupFolder.Text = b.Folder;
            BackupLast.Text = b.LastSuccess is { } last ? DateText.DateAndTime(last.FinishedAt, language) : SettingsText.BackupNone.For(language);
            var ok = b.Warning == BackupWarning.None;
            BackupPill.Tone = ok ? PillTone.Good : b.Warning == BackupWarning.LastFailed ? PillTone.Bad : PillTone.Warning;
            BackupPill.Text = (ok ? SettingsText.BackupOk : SettingsText.BackupAttention).For(language);
            BackupPill.Visibility = Visibility.Visible;
        }
        else
        {
            BackupWhen.Text = BackupFolder.Text = BackupLast.Text = "—";
            BackupPill.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>A row of the rate history.</summary>
    public sealed record HistoryRow(string Date, string Rate, string How, Visibility HowVisibility, string By, FlowDirection ByDirection, string Time);

    /// <summary>A row of the currency changes.</summary>
    public sealed record ChangeRow(string Date, string Time, string Change, string Rate, string By, FlowDirection ByDirection);
}
