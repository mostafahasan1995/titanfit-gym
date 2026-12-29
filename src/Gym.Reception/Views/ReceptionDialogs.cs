using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Gym.Camera;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;
using Gym.UI.Shell;
using Gym.UI.Station;

namespace Gym.Reception.Views;

/// <summary>The reception dialogs: renew, private training, member QR, phone, photo, pick a member.</summary>
internal static class ReceptionDialogs
{
    /// <summary>Months offered for the private training service.</summary>
    public static readonly int[] PrivateServiceMonths = [1, 3, 6, 12];

    /// <summary>The plan chosen first when it exists (v0.8: plans in days; 30 days was the 1-month plan).</summary>
    public const int DefaultPlanDays = 30;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// The member's data as an update request (to change one field and keep the others), with the version the screen
    /// loaded: an edit from another PC in between is then seen as a conflict (last edit wins, the admin gets an alert).
    /// </summary>
    public static UpdateMemberRequest ToUpdate(MemberDto member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return new UpdateMemberRequest(
            member.FirstName, member.LastName, member.FatherName, member.MotherName, member.BirthDate, member.BirthPlace,
            member.NationalNo, member.Phone, member.Notes, member.Type, member.Version > 0 ? member.Version : null);
    }

    /// <summary>
    /// Renew a membership: choose the plan, see the new dates and the price, pay in dollars or pounds
    /// (<paramref name="currency"/> preselected), confirm. The new subscription, or null. A member who came after his
    /// membership ended starts on the first day he came, or today when that is chosen (<paramref name="fromToday"/>: chosen
    /// already, for the smoke screenshots).
    /// </summary>
    public static async Task<SubscriptionDto?> RenewAsync(
        PageContext context, MemberDto member, ImageSource? photo, Currency currency = Currency.Usd, bool fromToday = false)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        var language = context.Language;

        // As it is now: a check-in on another PC since the page loaded him may be his first unpaid day (the start day shown).
        member = await context.Api.GetMemberAsync(member.Id).ConfigureAwait(true);
        var plans = await context.Api.GetPlansAsync().ConfigureAwait(true);
        var methods = await OfferedMethodsAsync(context).ConfigureAwait(true);
        var choices = plans.Select(p => new PeriodChoice(p.Days, p.Price, p.Id)).ToList();
        var person = Parts.Person(
            member.FullName,
            Parts.IdLine(member.MemberNoText, member.Phone, language),
            photo,
            CurrentLine(member.Membership, language));
        var view = new PeriodChoiceView(person, ReceptionText.Duration, choices, member.Membership?.EndDate, Today, preselect: DefaultPlanDays, currency: currency, methods: methods,
            unpaid: member.UnpaidVisits, fromToday: fromToday);
        SubscriptionDto? renewed = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionText.RenewTitle,
            Content = view,
            PrimaryText = ReceptionText.RenewConfirm,
            Tone = DialogTone.Gold,
            Width = 640,
            OnPrimary = () => TryAsync(context, async () =>
            {
                if (!view.Validate() || view.Selected?.PlanId is not { } planId)
                {
                    return false;
                }

                renewed = await context.Api.RenewMemberAsync(member.Id, planId, view.Payment, view.StartDate).ConfigureAwait(true);
                return true;
            }),
        }).ConfigureAwait(true);

        if (renewed is not null)
        {
            context.Ui.Toast(BidiText.FixNumbers(ReceptionText.RenewedUntil.Format(context.Language, DateText.ShortDate(renewed.EndDate, context.Language)), context.Language));

            // H3: the terms step when the member has not accepted the current version (never required: Skip).
            var status = await TermsStatusAsync(context, member.Id).ConfigureAwait(true);
            if (TermsStatus.AskAtRenewal(status))
            {
                await TermsDialogs.AcceptAsync(context, member, AcceptanceContext.Renewal, status).ConfigureAwait(true);
            }
        }

        return renewed;
    }

    /// <summary>The payment methods this PC offers (its copy, also offline); only cash when they cannot be read.</summary>
    public static async Task<IReadOnlyList<PaymentMethodDto>> OfferedMethodsAsync(PageContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return PaymentMethods.Offered(await context.Api.GetPaymentMethodsAsync().ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            return [];
        }
    }

    /// <summary>A member's status with the membership terms, or null when it cannot be read.</summary>
    public static async Task<AcceptanceStatusDto?> TermsStatusAsync(PageContext context, Guid memberId)
    {
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            return TermsStatus.Terms(await context.Api.GetAcceptanceStatusAsync(memberId: memberId).ConfigureAwait(true));
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>Buy or renew the private training service (months × the monthly fee). The new period, or null.</summary>
    public static async Task<SubscriptionDto?> PayPrivateServiceAsync(
        PageContext context, Guid trainerId, string name, string memberNoText, string? phone, SubscriptionStatusDto? service, ImageSource? photo,
        Currency currency = Currency.Usd)
    {
        ArgumentNullException.ThrowIfNull(context);
        var language = context.Language;
        var settings = await context.Api.GetSettingsAsync().ConfigureAwait(true);
        var fee = settings.PrivateTrainingMonthlyFee;
        var methods = await OfferedMethodsAsync(context).ConfigureAwait(true);
        var choices = PrivateServiceMonths.Select(m => new PeriodChoice(m, PrivateTrainingRules.CalculatePrice(m, fee), null)).ToList();
        var person = Parts.Person(name, Parts.IdLine(memberNoText, phone, language), photo, ServiceLine(service, language));
        var view = new PeriodChoiceView(person, ReceptionText.PrivateServiceDuration, choices, service?.EndDate, Today, preselect: 1, currency: currency, methods: methods);
        SubscriptionDto? paid = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionText.PayPrivateTitle,
            Message = ReceptionText.PayPrivateText,
            Content = view,
            PrimaryText = ReceptionText.PayConfirm,
            Tone = DialogTone.Gold,
            Width = 640,
            OnPrimary = () => TryAsync(context, async () =>
            {
                if (!view.Validate() || view.Selected is not { } choice)
                {
                    return false;
                }

                paid = await context.Api.AddPrivateServiceAsync(trainerId, choice.Length, view.Payment).ConfigureAwait(true);
                return true;
            }),
        }).ConfigureAwait(true);

        if (paid is not null)
        {
            context.Ui.Toast(BidiText.FixNumbers(ReceptionText.PrivatePaidUntil.Format(language, DateText.ShortDate(paid.EndDate, language)), language));
        }

        return paid;
    }

    /// <summary>
    /// v0.8: the receipt of a membership or private training payment as it prints (Syrian pounds only,
    /// <see cref="PaymentReceipt"/>), with Print (the Windows print dialog: the reception PCs have no receipt printer
    /// setting). Sample mode prints nothing.
    /// </summary>
    public static async Task ShowReceiptAsync(PageContext context, MemberDto member, SubscriptionDto payment)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(payment);
        var language = context.Language;
        string? method = null;
        if (payment.PaymentMethodId is not null)
        {
            try
            {
                method = PaymentMethods.NameOf(payment.PaymentMethodId, await context.Api.GetPaymentMethodsAsync(includeInactive: true).ConfigureAwait(true), language);
            }
            catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
            {
                method = null;
            }
        }

        var slip = PaymentReceipt.For(payment, member.FullName, member.MemberNoText, language, ExchangeRates.Current.RoundingStep, method);
        var paper = ReceiptView.Create(slip, ReceiptView.PaperWidth);
        paper.HorizontalAlignment = HorizontalAlignment.Center;
        paper.VerticalAlignment = VerticalAlignment.Top;
        var frame = new Border
        {
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 16, 12, 16),
            Child = paper,
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Background");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Line");
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionReceiptText.DialogTitle,
            Message = ReceptionReceiptText.DialogText,
            Content = frame,
            PrimaryText = ReceptionReceiptText.Print,
            SecondaryText = CommonText.Close,
            Width = 460,
            OnPrimary = () => Task.FromResult(PrintReceipt(context, slip)),
        }).ConfigureAwait(true);
    }

    /// <summary>Prints a receipt through the Windows print dialog (72 mm wide, at the top of the page). True when done.</summary>
    private static bool PrintReceipt(PageContext context, ReceiptSlip slip)
    {
        if (context.IsSample)
        {
            context.Ui.Toast(ReceptionReceiptText.SampleNotPrinted, ToastKind.Warning);
            return true;
        }

        var dialog = new PrintDialog();
        if (dialog.ShowDialog() != true)
        {
            return false;
        }

        try
        {
            var width = dialog.PrintableAreaWidth > 0 ? dialog.PrintableAreaWidth : ReceiptView.PaperWidth;
            var receipt = ReceiptView.Create(slip, Math.Min(width, ReceiptView.PrintWidth));
            receipt.HorizontalAlignment = HorizontalAlignment.Center;
            receipt.VerticalAlignment = VerticalAlignment.Top;
            var page = new Border { Width = width, Background = Brushes.White, Child = receipt };
            page.Measure(new Size(width, double.PositiveInfinity));
            var height = Math.Max(page.DesiredSize.Height, 1);
            page.Arrange(new Rect(0, 0, width, height));
            page.UpdateLayout();
            dialog.PrintVisual(page, "TITANFIT " + ReceptionReceiptText.DialogTitle.For(slip.Language));
            context.Ui.Toast(ReceptionReceiptText.Printed);
            return true;
        }
#pragma warning disable CA1031 // Any printer problem is shown to the staff instead of closing the app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            context.Ui.Toast(ReceptionText.PrintFailed.Format(context.Language, ex.Message), ToastKind.Error);
            return false;
        }
    }

    /// <summary>Shows the member QR again (copy, save, print) and can issue a new one. True when a new QR was issued.</summary>
    public static async Task<bool> ShowQrAsync(PageContext context, MemberDto member)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        var qr = new MemberQrView { Ui = context.Ui, QrSize = 236 };
        qr.Show(member.QrCode, SyncText.MemberNumberText(member.MemberNoText, UiLanguage.Current), member.FullName);
        var reissued = false;
        var reissue = new Button
        {
            Content = ReceptionText.ReissueQr.For(context.Language),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 16, 0, 0),
        };
        reissue.SetResourceReference(FrameworkElement.StyleProperty, "Button.Ghost");
        ThemeAssist.SetIcon(reissue, UiIcons.Renew);
        reissue.Click += async (_, _) =>
        {
            var sure = await context.Ui.ConfirmAsync(ReceptionText.ReissueQrTitle, ReceptionText.ReissueQrText, ReceptionText.ReissueQr, danger: true).ConfigureAwait(true);
            if (!sure)
            {
                return;
            }

            try
            {
                var code = await context.Api.ReissueQrCodeAsync(member.Id).ConfigureAwait(true);
                qr.Show(code.QrCode, SyncText.MemberNumberText(member.MemberNoText, UiLanguage.Current), member.FullName);
                reissued = true;
                context.Ui.Toast(ReceptionText.QrReissued);
            }
            catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException)
            {
                ReceptionErrors.Show(context, ex);
            }
        };
        var content = new StackPanel();
        content.Children.Add(qr);
        content.Children.Add(reissue);
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionText.MemberQrTitle,
            Content = content,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
            Width = 640,
        }).ConfigureAwait(true);
        return reissued;
    }

    /// <summary>Change the phone number. The updated member, or null.</summary>
    public static async Task<MemberDto?> EditPhoneAsync(PageContext context, MemberDto member)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        var input = new PhoneInput(member.Phone);
        var noMessages = new CheckBox
        {
            Content = Gym.Admin.Pages.MessagesText.NoMessages.Current,
            IsChecked = member.NoMessages,
            Margin = new Thickness(0, 10, 0, 0),
        };
        MemberDto? updated = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionText.EditPhoneTitle,
            Content = new StackPanel { Children = { input, noMessages } },
            PrimaryText = CommonText.Save,
            Width = 520,
            OnPrimary = () => TryAsync(context, async () =>
            {
                updated = await context.Api.UpdateMemberAsync(member.Id, ToUpdate(member) with { Phone = input.Phone, NoMessages = noMessages.IsChecked == true }).ConfigureAwait(true);
                return true;
            }),
        }).ConfigureAwait(true);

        if (updated is not null)
        {
            context.Ui.Toast(ReceptionText.PhoneSaved);
        }

        return updated;
    }

    /// <summary>Take a new photo with the webcam and upload it. True when saved.</summary>
    public static async Task<bool> ChangePhotoAsync(PageContext context, MemberDto member)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        var view = new PhotoCaptureView(context.Station.CameraName, context.IsSample);
        var saved = await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionText.ChangePhotoTitle,
            Content = view,
            PrimaryText = ReceptionText.SavePhoto,
            Width = 480,
            OnPrimary = () => TryAsync(context, async () =>
            {
                if (!view.Validate() || view.Photo is not { } photo)
                {
                    return false;
                }

                await context.Api.UploadMemberPhotoAsync(member.Id, photo, "image/jpeg").ConfigureAwait(true);
                return true;
            }),
        }).ConfigureAwait(true);

        if (saved)
        {
            context.Ui.Toast(ReceptionText.PhotoSaved);
        }

        return saved;
    }

    /// <summary>Search and pick a member, then run <paramref name="onPicked"/> (the dialog stays open when it fails).</summary>
    public static async Task<MemberSummary?> PickMemberAsync(
        PageContext context, LocalText title, LocalText primary, Func<MemberSummary, bool> canPick, Func<MemberSummary, string?> note, Func<MemberSummary, Task> onPicked)
    {
        ArgumentNullException.ThrowIfNull(context);
        var view = new MemberPickerView(context.Api, canPick, note);
        await view.LoadAsync().ConfigureAwait(true);
        MemberSummary? picked = null;
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = title,
            Content = view,
            PrimaryText = primary,
            Width = 620,
            OnPrimary = () => TryAsync(context, async () =>
            {
                if (!view.Validate() || view.Selected is not { } member)
                {
                    return false;
                }

                await onPicked(member).ConfigureAwait(true);
                picked = member;
                return true;
            }),
        }).ConfigureAwait(true);
        return picked;
    }

    /// <summary>"Valid until 26 Dec 2026" / "Expired on 20 Nov 2026" / "No subscription yet".</summary>
    public static string CurrentLine(SubscriptionStatusDto? membership, AppLanguage language) => membership switch
    {
        null => ReceptionText.StatusNoSubscription.For(language),
        { Status: SubscriptionStatus.Expired } expired => ReceptionText.ExpiredOn.Format(language, DateText.ShortDate(expired.EndDate, language)),
        { } valid => ReceptionText.ValidUntil.Format(language, DateText.ShortDate(valid.EndDate, language)),
    };

    /// <summary>"Private training paid until 15 Dec 2026" / "Private training not paid" / "... ended on ...".</summary>
    public static string ServiceLine(SubscriptionStatusDto? service, AppLanguage language) => service switch
    {
        null => ReceptionText.ServiceNotPaid.For(language),
        { Status: SubscriptionStatus.Expired } expired => ReceptionText.ServiceEndedOn.Format(language, DateText.ShortDate(expired.EndDate, language)),
        { } valid => ReceptionText.ServicePaidUntil.Format(language, DateText.ShortDate(valid.EndDate, language)),
    };

    /// <summary>Runs a dialog action; a server refusal shows as a red toast and keeps the dialog open.</summary>
    private static async Task<bool> TryAsync(PageContext context, Func<Task<bool>> action)
    {
        try
        {
            return await action().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is GymApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            ReceptionErrors.Show(context, ex);
            return false;
        }
    }
}
