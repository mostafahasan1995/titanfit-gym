using System.Windows;
using Gym.Admin.Logic;
using Gym.Contracts;
using Gym.UI;
using Gym.UI.Shell;

namespace Gym.Admin.Pages;

/// <summary>The Reset data page's strings (v0.8, owner 2026-12-09).</summary>
public static class ResetDataText
{
    public static LocalText Nav { get; } = new("Reset data", "تصفير البيانات");

    public static LocalText WarningTitle { get; } = new("This deletes all the activity data", "هذا يحذف كل بيانات النشاط");

    public static LocalText WarningText { get; } = new(
        "Use it to start clean after testing. A backup is taken first; if it fails, nothing is deleted. The setup stays. "
        + "The Reception and Cafeteria PCs clear their copy by themselves at their next sync.",
        "استخدمه لبدء العمل من جديد بعد فترة التجربة. تُؤخذ نسخة احتياطية أولًا، وإذا فشلت لا يُحذف شيء. تبقى الإعدادات والتهيئة. "
        + "أجهزة الاستقبال والكافتيريا تمسح نسختها المحلية تلقائيًا عند المزامنة التالية.");

    public static LocalText DeletedTitle { get; } = new("Deleted", "ما يُحذف");

    public static LocalText KeptTitle { get; } = new("Kept", "ما يبقى");

    public static LocalText DeletedMembers { get; } = new(
        "Members, with their photos, QR codes, fingerprints, custom fields and change log",
        "المشتركون مع صورهم ورموز QR والبصمات والحقول الإضافية وسجل التعديلات");

    public static LocalText DeletedPayments { get; } = new(
        "Subscriptions, private training payments and trainer links",
        "الاشتراكات ودفعات التدريب الخاص وربط المتدربين بالمدربين");

    public static LocalText DeletedCheckIns { get; } = new("Check-ins", "سجلات الدخول");

    public static LocalText DeletedCafeteria { get; } = new(
        "Cafeteria sales and receipts, stock movements (the stock becomes 0), stock counts and shifts",
        "مبيعات الكافتيريا وإيصالاتها، حركات المخزون (يصبح المخزون صفرًا)، الجرد والورديات");

    public static LocalText DeletedAttendance { get; } = new(
        "Staff attendance punches and corrections, schedule day changes, leave, overtime and absence reviews",
        "بصمات دوام الموظفين وتصحيحاتها، تعديلات أيام الجدول، الإجازات، العمل الإضافي ومراجعات الغياب");

    public static LocalText DeletedMoney { get; } = new(
        "Payrolls and payslips, bonuses and deductions, penalties, expenses and trainer ratings",
        "كشوف الرواتب وقسائمها، المكافآت والخصومات، العقوبات، المصاريف وتقييمات المدربين");

    public static LocalText DeletedStations { get; } = new(
        "The alerts from the stations and the changes they sent",
        "تنبيهات المحطات والتغييرات التي أرسلتها");

    public static LocalText DeletedNumbers { get; } = new(
        "Member numbers and receipt numbers start again from 1",
        "أرقام المشتركين وأرقام الإيصالات تبدأ من 1 من جديد");

    public static LocalText KeptStaff { get; } = new("Staff, their logins and positions, and the permissions", "الموظفون وحساباتهم ووظائفهم، والصلاحيات");

    public static LocalText KeptShifts { get; } = new("Work shifts and the gym hours", "الورديات وساعات عمل النادي");

    public static LocalText KeptPlans { get; } = new("Plans and prices, cafeteria items and categories", "الخطط والأسعار، أصناف الكافتيريا وفئاتها");

    public static LocalText KeptSettings { get; } = new("Settings, exchange rates and their history", "الإعدادات، أسعار الصرف وسجلها");

    public static LocalText KeptLists { get; } = new("Lists, custom field definitions and pay rules", "القوائم، تعريفات الحقول الإضافية وقواعد الأجور");

    public static LocalText KeptDocuments { get; } = new("Document templates and staff contracts", "نماذج الوثائق وعقود الموظفين");

    public static LocalText KeptBackups { get; } = new("The backups on disk (a new one is taken first)", "النسخ الاحتياطية على القرص (وتُؤخذ نسخة جديدة أولًا)");

    public static LocalText Password { get; } = new("Your password", "كلمة المرور الخاصة بك");

    public static LocalText PasswordHint { get; } = new(
        "Type your own password again to confirm it is you.",
        "اكتب كلمة المرور الخاصة بك مرة أخرى للتأكيد.");

    public static LocalText ResetButton { get; } = new("Reset data", "تصفير البيانات");

    public static LocalText ConfirmTitle { get; } = new("Reset all the activity data?", "تصفير كل بيانات النشاط؟");

    public static LocalText ConfirmText { get; } = new(
        "Members, payments, check-ins, sales, stock, attendance, leave, payroll and expenses will be deleted for good. "
        + "A backup is taken first: only restoring it brings them back.",
        "سيُحذف المشتركون والدفعات وسجلات الدخول والمبيعات والمخزون والدوام والإجازات والرواتب والمصاريف نهائيًا. "
        + "تُؤخذ نسخة احتياطية أولًا، ولا يمكن استرجاعها إلا باستعادة هذه النسخة.");

    public static LocalText Working { get; } = new("Taking a backup, then deleting the data…", "جارٍ أخذ نسخة احتياطية ثم حذف البيانات…");

    public static LocalText DoneTitle { get; } = new("The data was reset", "تم تصفير البيانات");

    public static LocalText DoneSummary { get; } = new(
        "{0}: {1} members, {2} payments, {3} check-ins and {4} sales deleted ({5} records in all).",
        "{0}: حُذف {1} مشتركًا و{2} دفعة و{3} سجل دخول و{4} عملية بيع ({5} سجلًا بالمجموع).");

    public static LocalText BackupLabel { get; } = new("Backup taken just before:", "النسخة الاحتياطية المأخوذة قبل التصفير:");

    public static LocalText DoneMessage { get; } = new(
        "The activity data was deleted. The backup taken just before is {0} in the backup folder.",
        "حُذفت بيانات النشاط. النسخة الاحتياطية المأخوذة قبل ذلك هي {0} في مجلد النسخ الاحتياطي.");

    public static LocalText WrongPassword { get; } = new("The password is not right. Nothing was deleted.", "كلمة المرور غير صحيحة. لم يُحذف شيء.");

    public static LocalText BackupFailed { get; } = new(
        "The backup failed, so nothing was deleted. Check the backup drive on the Backups page and try again.",
        "فشل النسخ الاحتياطي، لذلك لم يُحذف شيء. تحقّق من قرص النسخ الاحتياطي في صفحة النسخ الاحتياطي ثم حاول مجددًا.");

    public static LocalText AdministratorOnly { get; } = new("Only a full administrator can reset the data.", "تصفير البيانات للمسؤول الكامل فقط.");

    public static LocalText Failed { get; } = new("The reset did not work. Nothing was deleted.", "لم ينجح التصفير. لم يُحذف شيء.");
}

/// <summary>
/// Reset data (v0.8, owner 2026-12-09; docs/PLAN.md "v0.8 (owner, 2026-12-09)"): the warning, what goes and what stays,
/// the own password and the red button with one confirm dialog, then the result with the backup's file name.
/// </summary>
public partial class ResetDataPage : PageView
{
    /// <summary>The page id (sidebar, screenshots, <see cref="AdminAccess"/>).</summary>
    public const string Id = "reset-data";

    private ResetDataResultDto? result;

    public ResetDataPage(PageContext context)
        : base(context)
    {
        InitializeComponent();
        ShowLists();
    }

    public override void OnLanguageChanged()
    {
        ShowLists();
        ShowResult();
        PasswordField.Error = null;
        HideBarError();
    }

    private void ShowLists()
    {
        var language = Context.Language;
        DeletedList.ItemsSource = ResetDataView.Deleted.Select(t => t.For(language)).ToList();
        KeptList.ItemsSource = ResetDataView.Kept.Select(t => t.For(language)).ToList();
    }

    private void ShowResult()
    {
        if (result is not { } done)
        {
            ResultCard.Visibility = Visibility.Collapsed;
            return;
        }

        ResultSummary.Text = ResetDataView.Summary(done, Context.Language);
        ResultBackup.Text = done.BackupFileName;
        ResultCard.Visibility = Visibility.Visible;
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        ResetButton.IsEnabled = ResetDataView.CanReset(PasswordInput.Password);
        PasswordField.Error = null;
    }

    private async void OnResetClick(object sender, RoutedEventArgs e)
    {
        if (!ResetDataView.CanReset(PasswordInput.Password)
            || !await Context.Ui.ConfirmAsync(ResetDataText.ConfirmTitle, ResetDataText.ConfirmText, ResetDataText.ResetButton, danger: true).ConfigureAwait(true))
        {
            return;
        }

        if (await RunResetAsync(PasswordInput.Password).ConfigureAwait(true))
        {
            await ShowDoneMessageAsync().ConfigureAwait(true);
        }
    }

    /// <summary>Sends the reset (backup first on the server). True when it worked; a refusal shows on the page.</summary>
    private async Task<bool> RunResetAsync(string password)
    {
        HideBarError();
        PasswordField.Error = null;
        ResetButton.IsEnabled = false;
        try
        {
            result = await Context.Ui.RunBusyAsync(() => Context.Api.ResetDataAsync(new ResetDataRequest(password)), ResetDataText.Working).ConfigureAwait(true);
            PasswordInput.Clear();
            ShowResult();
            return true;
        }
#pragma warning disable CA1031 // Every refusal is shown on the page (nothing was deleted then).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            if (ErrorText.IsSessionExpired(ex))
            {
                return false;
            }

            var (message, place, detail) = ResetDataView.Error(ex);
            if (place == ResetDataView.ErrorPlace.Password)
            {
                PasswordField.Error = message.For(Context.Language);
            }
            else
            {
                BarError.Text = message.For(Context.Language);
                BarError.Visibility = Visibility.Visible;
                BarDetail.Text = detail ?? "";
                BarDetail.Visibility = string.IsNullOrWhiteSpace(detail) ? Visibility.Collapsed : Visibility.Visible;
            }

            return false;
        }
        finally
        {
            ResetButton.IsEnabled = ResetDataView.CanReset(PasswordInput.Password);
        }
    }

    private Task ShowDoneMessageAsync() => result is { } done
        ? Context.Ui.ShowMessageAsync(ResetDataText.DoneTitle, new LocalText(
            ResetDataText.DoneMessage.Format(AppLanguage.English, done.BackupFileName),
            ResetDataText.DoneMessage.Format(AppLanguage.Arabic, BidiText.Ltr(done.BackupFileName))))
        : Task.CompletedTask;

    private void HideBarError()
    {
        BarError.Visibility = Visibility.Collapsed;
        BarDetail.Visibility = Visibility.Collapsed;
    }

    /// <summary>Smoke screenshots: the password typed and the one confirm dialog open.</summary>
    internal void ConfirmForSmoke()
    {
        PasswordInput.Password = Gym.Client.Sample.SampleGymApi.SamplePassword;
        _ = Context.Ui.ConfirmAsync(ResetDataText.ConfirmTitle, ResetDataText.ConfirmText, ResetDataText.ResetButton, danger: true);
    }

    /// <summary>Smoke screenshots: a wrong password refused under the field (nothing deleted).</summary>
    internal async Task WrongPasswordForSmokeAsync()
    {
        PasswordInput.Password = "not-my-password";
        await RunResetAsync(PasswordInput.Password).ConfigureAwait(true);
    }

    /// <summary>Smoke screenshots: the reset done (the sample keeps its data): the result card and the message.</summary>
    internal async Task DoneForSmokeAsync()
    {
        PasswordInput.Password = Gym.Client.Sample.SampleGymApi.SamplePassword;
        if (await RunResetAsync(PasswordInput.Password).ConfigureAwait(true))
        {
            _ = ShowDoneMessageAsync();
        }
    }
}
