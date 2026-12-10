using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.Reception.Logic;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Controls;
using Gym.UI.Hardware;
using Gym.UI.Shell;

namespace Gym.Reception.Views;

/// <summary>
/// A member's fingerprints (H1): enrol a finger with the reader (it asks for the same finger a few times) and, for an
/// admin, the enrolled fingers with Remove. Enrolment needs the server; matching runs on the PC with the vendor SDK.
/// </summary>
internal static class FingerprintDialogs
{
    /// <summary>The presses the ZKTeco reader merges into one template (the progress text).</summary>
    public const int Presses = ZkfpCodes.EnrollPresses;

    /// <summary>Asks for the finger and reads it. Null when cancelled or the reader is not connected.</summary>
    public static async Task<(FingerPosition Finger, FingerprintEnrollment Enrollment)?> ReadAsync(PageContext context, IFingerprintReader reader)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(reader);
        var language = context.Language;
        var choices = Enum.GetValues<FingerPosition>().Select(f => new FingerChoice(f, ReceptionHrText.FingerName(f).For(language))).ToList();
        var fingers = new ComboBox { ItemsSource = choices, DisplayMemberPath = nameof(FingerChoice.Name) };
        fingers.SelectedItem = choices.First(c => c.Finger == FingerPosition.RightIndex);
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 12, 2, 0) };
        status.SetResourceReference(FrameworkElement.StyleProperty, "Text.Caption");
        var panel = new StackPanel();
        panel.Children.Add(new FormField { Label = ReceptionHrText.Finger.For(language), Content = fingers });
        panel.Children.Add(status);

        (FingerPosition, FingerprintEnrollment)? read = null;
        using var cancel = new CancellationTokenSource();
        var done = await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionHrText.EnrollTitle,
            Message = ReceptionHrText.EnrollText,
            Content = panel,
            PrimaryText = ReceptionHrText.EnrollStart,
            OnPrimary = async () =>
            {
                if (fingers.SelectedItem is not FingerChoice choice)
                {
                    return false;
                }

                status.Text = ReceptionHrText.EnrollWaiting.For(language);
                try
                {
                    var progress = new Progress<int>(presses =>
                        status.Text = BidiText.FixNumbers(ReceptionHrText.EnrollProgress.Format(language, presses, Presses), language));
                    var enrollment = await reader.EnrollAsync(progress, cancel.Token).ConfigureAwait(true);
                    read = (choice.Finger, enrollment);
                    return true;
                }
                catch (Exception ex) when (KioskText.ReaderProblem(ex) is { } problem)
                {
                    // v0.8: not connected (also pulled out meanwhile), or the presses did not give one template.
                    status.Text = problem.For(language);
                    return false;
                }
                catch (OperationCanceledException)
                {
                    return false;
                }
            },
        }).ConfigureAwait(true);
        await cancel.CancelAsync().ConfigureAwait(true);
        return done ? read : null;
    }

    /// <summary>Enrols a finger of a member who exists (needs the server). True when saved.</summary>
    public static async Task<bool> EnrollAsync(PageContext context, IFingerprintReader reader, Guid memberId)
    {
        if (await ReadAsync(context, reader).ConfigureAwait(true) is not { } read)
        {
            return false;
        }

        return await SaveAsync(context, memberId, read.Finger, read.Enrollment).ConfigureAwait(true);
    }

    /// <summary>Sends a finger read on this PC to the server for the member. True when saved; a failure is a toast.</summary>
    public static async Task<bool> SaveAsync(PageContext context, Guid memberId, FingerPosition finger, FingerprintEnrollment enrollment)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(enrollment);
        var language = context.Language;
        try
        {
            await context.Api.EnrollMemberFingerprintAsync(
                memberId, new EnrollFingerprintRequest(finger, enrollment.Format, enrollment.Template, enrollment.Device)).ConfigureAwait(true);
            context.Ui.Toast(ReceptionHrText.Enrolled);
            return true;
        }
        catch (Exception ex) when (ex is GymApiException or HttpRequestException or TaskCanceledException)
        {
            var why = ex is HttpRequestException or TaskCanceledException ? ReceptionHrText.EnrollNeedsServer.For(language) : ReceptionErrors.Describe(ex, language);
            context.Ui.Toast(ReceptionHrText.EnrollFailed.Format(language, why), ToastKind.Error);
            return false;
        }
    }

    /// <summary>An admin: the member's enrolled fingers, each with Remove. True when one was removed.</summary>
    public static async Task<bool> ManageAsync(PageContext context, MemberDto member)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(member);
        var language = context.Language;
        var fingerprints = (await context.Api.GetMemberFingerprintsAsync(member.Id).ConfigureAwait(true)).ToList();
        var changed = false;
        var list = new StackPanel();

        void Fill()
        {
            list.Children.Clear();
            if (fingerprints.Count == 0)
            {
                var none = new TextBlock { Text = ReceptionHrText.NoFingerprints.For(language), TextWrapping = TextWrapping.Wrap };
                none.SetResourceReference(FrameworkElement.StyleProperty, "Text.Body");
                list.Children.Add(none);
                return;
            }

            foreach (var fingerprint in fingerprints)
            {
                list.Children.Add(Row(fingerprint));
            }
        }

        FrameworkElement Row(FingerprintDto fingerprint)
        {
            var card = new Border { Margin = new Thickness(0, 0, 0, 10) };
            card.SetResourceReference(FrameworkElement.StyleProperty, "Card.Inset");
            var row = new DockPanel();
            var remove = new Button { Content = ReceptionHrText.RemoveFinger.For(language), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            remove.SetResourceReference(FrameworkElement.StyleProperty, "Button.Secondary");
            ThemeAssist.SetIcon(remove, UiIcons.Trash);
            remove.Click += async (_, _) =>
            {
                if (!await context.Ui.ConfirmAsync(ReceptionHrText.RemoveTitle, ReceptionHrText.RemoveText, ReceptionHrText.RemoveFinger, danger: true).ConfigureAwait(true))
                {
                    return;
                }

                try
                {
                    await context.Api.DeleteFingerprintAsync(fingerprint.Id).ConfigureAwait(true);
                    fingerprints.Remove(fingerprint);
                    changed = true;
                    context.Ui.Toast(ReceptionHrText.Removed);
                    Fill();
                }
                catch (Exception ex) when (ex is GymApiException or HttpRequestException or TaskCanceledException)
                {
                    ReceptionErrors.Show(context, ex);
                }
            };
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);

            var text = new StackPanel();
            var name = new TextBlock { Text = ReceptionHrText.FingerName(fingerprint.Finger).For(language), TextWrapping = TextWrapping.Wrap };
            name.SetResourceReference(FrameworkElement.StyleProperty, "Text.Strong");
            text.Children.Add(name);
            var when = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) };
            when.SetResourceReference(FrameworkElement.StyleProperty, "Text.Caption");
            BidiText.SetText(when, BidiText.FixNumbers(
                ReceptionHrText.EnrolledOn.Format(language, DateText.ShortDate(DateOnly.FromDateTime(fingerprint.EnrolledAt.ToLocalTime()), language), fingerprint.EnrolledBy),
                language));
            text.Children.Add(when);
            row.Children.Add(text);
            card.Child = row;
            return card;
        }

        Fill();
        await context.Ui.ShowDialogAsync(new DialogRequest
        {
            Title = ReceptionHrText.ManageFingerprints,
            Content = list,
            PrimaryText = CommonText.Close,
            SecondaryText = null,
        }).ConfigureAwait(true);
        return changed;
    }

    /// <summary>A finger in the picker.</summary>
    public sealed record FingerChoice(FingerPosition Finger, string Name);
}
