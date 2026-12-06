namespace Gym.UI;

/// <summary>What the station status chip shows (Reception, Cafeteria).</summary>
public enum SyncChipState
{
    /// <summary>The server answers and nothing waits: the plain chip with a green light.</summary>
    Online,

    /// <summary>The changes waiting just reached the server: green "Synced · online" for a moment (the sync-done tone).</summary>
    JustSynced,

    /// <summary>Changes are being sent (aqua).</summary>
    Sending,

    /// <summary>The server stopped answering a moment ago: calm aqua "Reconnecting…" while the PC looks for it again.</summary>
    Reconnecting,

    /// <summary>The server has not answered for a while: amber "Offline · N waiting". Work goes on on this PC.</summary>
    Offline,
}

/// <summary>The chip's two lines: the state ("Offline · 3 waiting") and the last sync ("Last sync 10:15").</summary>
public sealed record SyncChipView(SyncChipState State, string Text, string SubText);

/// <summary>
/// The station status chip (H2 stage 2): the state and, on a second line, the last sync or since when changes wait. Right
/// after the server stops answering the chip says "Reconnecting…" (the station retries and looks for the server on the LAN
/// by its id); after <see cref="ReconnectWindow"/> without an answer it says "Offline". Nothing blocks: work goes on.
/// </summary>
public static class SyncChip
{
    /// <summary>How long after the last sync a lost server counts as "reconnecting" rather than "offline".</summary>
    public static readonly TimeSpan ReconnectWindow = TimeSpan.FromMinutes(3);

    public static SyncChipState StateOf(bool online, bool syncing, int pending, DateTime? lastSyncUtc, DateTime nowUtc, bool justSynced)
    {
        if (!online)
        {
            return lastSyncUtc is { } last && nowUtc - last < ReconnectWindow ? SyncChipState.Reconnecting : SyncChipState.Offline;
        }

        if (pending > 0 || syncing)
        {
            return SyncChipState.Sending;
        }

        return justSynced ? SyncChipState.JustSynced : SyncChipState.Online;
    }

    /// <summary>The chip's text and second line, numbers in reading order for Arabic.</summary>
    public static SyncChipView For(SyncChipState state, int pending, DateTime? lastSyncUtc, DateTime? oldestPendingUtc, AppLanguage language)
    {
        var text = state switch
        {
            SyncChipState.Offline => pending > 0 ? SyncText.OfflinePending.Format(language, pending) : SyncText.Offline.For(language),
            SyncChipState.Reconnecting => pending > 0 ? NetworkText.ReconnectingPending.Format(language, pending) : NetworkText.Reconnecting.For(language),
            SyncChipState.Sending => pending > 0 ? SyncText.OnlinePending.Format(language, pending) : SyncText.Syncing.For(language),
            SyncChipState.JustSynced => SyncText.Synced.For(language),
            _ => SyncText.Online.For(language),
        };

        string sub;
        if (state == SyncChipState.Sending && pending > 0 && oldestPendingUtc is { } since)
        {
            sub = NetworkText.ChipWaitingSince.Format(language, When(since, language));
        }
        else if (lastSyncUtc is { } last)
        {
            sub = (state is SyncChipState.Online or SyncChipState.JustSynced ? NetworkText.ChipSyncedAt : NetworkText.ChipLastSync).Format(language, When(last, language));
        }
        else
        {
            sub = SyncText.NeverSynced.For(language);
        }

        return new SyncChipView(state, BidiText.FixNumbers(text, language), BidiText.FixNumbers(sub, language));
    }

    /// <summary>"10:42" for a time today (local), else the day and the time.</summary>
    public static string When(DateTime utc, AppLanguage language) =>
        DateOnly.FromDateTime(utc.ToLocalTime()) == DateOnly.FromDateTime(DateTime.Now) ? DateText.Time(utc) : DateText.DateAndTime(utc, language);
}
