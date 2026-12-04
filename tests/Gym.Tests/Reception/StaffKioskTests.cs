using System.Net;
using Gym.Client;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Attendance;
using Gym.UI.Hardware;

namespace Gym.Tests.Reception;

/// <summary>The staff attendance kiosk's logic (H1): scans, the result card, who is in now, durations, sounds, fingers.</summary>
public sealed class StaffKioskTests
{
    private const string Card = "TFS-STAFF0000000000000000012";
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    // What a scan is

    [Theory]
    [InlineData(Card, KioskScanKind.StaffCard, Card)]
    [InlineData(" tfs-staff0000000000000000012 ", KioskScanKind.StaffCard, Card)]
    [InlineData("TF1-ABCDEFGHJKMNPQRSTVWXYZ01", KioskScanKind.MemberCard, "TF1-ABCDEFGHJKMNPQRSTVWXYZ01")]
    [InlineData("01020011223", KioskScanKind.NationalNo, "01020011223")]
    [InlineData("٠١٠٢٠٠١١٢٢٣", KioskScanKind.NationalNo, "01020011223")]
    [InlineData("نور|خالد|المصري|هالة|14/03/1999|دمشق|01234567890", KioskScanKind.NationalNo, "01234567890")]
    [InlineData("hello there", KioskScanKind.Unreadable, "hello there")]
    [InlineData("   ", KioskScanKind.Unreadable, "")]
    public void A_scan_is_a_staff_card_an_ID_card_a_member_card_or_unreadable(string text, KioskScanKind kind, string value)
    {
        var scan = KioskInput.Classify(text);

        Assert.Equal(kind, scan.Kind);
        Assert.Equal(value, scan.Value);
    }

    [Fact]
    public void Only_staff_cards_and_ID_cards_are_sent()
    {
        Assert.Equal(new PunchRequest("Reception 1", Code: Card), KioskInput.RequestFor(KioskInput.Classify(Card), "Reception 1"));
        Assert.Equal(new PunchRequest("Admin desk", NationalNo: "01020011223"), KioskInput.RequestFor(KioskInput.Classify("01020011223"), "Admin desk"));
        Assert.Null(KioskInput.RequestFor(KioskInput.Classify("TF1-ABCDEFGHJKMNPQRSTVWXYZ01"), "Reception 1"));
        Assert.Null(KioskInput.RequestFor(KioskInput.Classify("nothing"), "Reception 1"));
    }

    // The result card

    [Fact]
    public void In_on_time_is_green_with_the_shift_and_no_notes()
    {
        var card = KioskCard.For(Result(PunchDirection.In, At(7, 3)), AppLanguage.English);

        Assert.Equal(KioskTone.Good, card.Tone);
        Assert.Equal("Clocked in", card.Headline);
        Assert.Equal("سارة منصور", card.Name);
        Assert.Equal("Receptionist", card.Position);
        Assert.Equal("IN", card.Direction);
        Assert.Equal(DateText.Time(At(7, 3)), card.Time);
        Assert.Equal("07:00–15:00", card.Shift);
        Assert.Null(card.Worked);
        Assert.Empty(card.Notes);
        Assert.Equal(KioskSound.Ok, card.Sound);
        Assert.True(card.IsIn);
    }

    [Fact]
    public void A_late_in_shows_the_late_minutes()
    {
        var card = KioskCard.For(Result(PunchDirection.In, At(7, 25), late: 25), AppLanguage.English);

        var note = Assert.Single(card.Notes);
        Assert.Equal("Late: 25 min after the shift start", note.Text);
        Assert.Equal(KioskTone.Warning, note.Tone);
        Assert.Equal(KioskTone.Good, card.Tone);
    }

    [Fact]
    public void An_out_after_the_shift_shows_the_time_worked_and_the_overtime()
    {
        var card = KioskCard.For(Result(PunchDirection.Out, At(15, 40), overtime: 40, worked: 517), AppLanguage.English);

        Assert.Equal(KioskTone.Info, card.Tone);
        Assert.Equal("Clocked out", card.Headline);
        Assert.Equal("OUT", card.Direction);
        Assert.Equal("8 h 37 min", card.Worked);
        Assert.Equal(new[] { "Overtime today: 40 min outside the shift" }, card.Notes.Select(n => n.Text));
        Assert.False(card.IsIn);
    }

    [Fact]
    public void An_early_out_shows_the_minutes_before_the_shift_end()
    {
        var card = KioskCard.For(Result(PunchDirection.Out, At(14, 35), early: 25, worked: 455), AppLanguage.English);

        Assert.Equal("Left early: 25 min before the shift end", Assert.Single(card.Notes).Text);
    }

    [Fact]
    public void The_same_punch_is_amber_with_a_warning_sound()
    {
        var card = KioskCard.For(Result(PunchDirection.Out, At(15, 40), outcome: PunchOutcome.SamePunch, worked: 517), AppLanguage.English);

        Assert.Equal(KioskTone.Warning, card.Tone);
        Assert.Equal("Already recorded", card.Headline);
        Assert.Equal("OUT", card.Direction);
        Assert.Equal(KioskSound.Warning, card.Sound);
        Assert.StartsWith("Scanned twice within 2 minutes", card.Notes[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void An_unknown_card_and_an_inactive_employee_are_red_and_record_nothing()
    {
        var unknown = KioskCard.For(new PunchResultDto(PunchOutcome.UnknownCard, null, null, null, null, null, null, null), AppLanguage.English);
        var inactive = KioskCard.For(
            new PunchResultDto(PunchOutcome.StaffInactive, null, 9, "وائل عبدو", "Receptionist", "موظف استقبال", null, null), AppLanguage.Arabic);

        Assert.Equal((KioskTone.Bad, "Unknown card", KioskSound.Denied), (unknown.Tone, unknown.Headline, unknown.Sound));
        Assert.Null(unknown.Name);
        Assert.Null(unknown.Direction);
        Assert.Equal((KioskTone.Bad, "الموظف غير فعّال", KioskSound.Denied), (inactive.Tone, inactive.Headline, inactive.Sound));
        Assert.Equal("وائل عبدو", inactive.Name);
        Assert.Equal("موظف استقبال", inactive.Position);
    }

    [Fact]
    public void A_day_without_a_shift_says_the_time_counts_as_overtime()
    {
        var result = Result(PunchDirection.In, At(9, 0)) with { ShiftStart = null, ShiftEnd = null };

        var card = KioskCard.For(result, AppLanguage.English);

        Assert.Equal("No shift today", card.Shift);
        Assert.Equal("No shift today: the time is recorded as overtime.", Assert.Single(card.Notes).Text);
    }

    [Fact]
    public void The_card_in_Arabic()
    {
        var card = KioskCard.For(Result(PunchDirection.Out, At(15, 40), overtime: 40, worked: 520), AppLanguage.Arabic);

        Assert.Equal("تم تسجيل الخروج", card.Headline);
        Assert.Equal("خروج", card.Direction);
        Assert.Equal("موظف استقبال", card.Position);
        Assert.Equal("8 ساعات و40 دقيقة", card.Worked);
        Assert.Equal("عمل إضافي اليوم: 40 دقيقة خارج المناوبة", Assert.Single(card.Notes).Text);
    }

    [Theory]
    [InlineData(KioskProblem.Unreadable, KioskTone.Warning, KioskSound.Warning, "Card not read")]
    [InlineData(KioskProblem.MemberCard, KioskTone.Warning, KioskSound.Warning, "Member card")]
    [InlineData(KioskProblem.FingerNotRecognised, KioskTone.Bad, KioskSound.Denied, "Fingerprint not recognised")]
    [InlineData(KioskProblem.NotAllowed, KioskTone.Bad, KioskSound.Denied, "Not allowed")]
    [InlineData(KioskProblem.NotServerPc, KioskTone.Bad, KioskSound.Denied, "Works on the server PC only")]
    [InlineData(KioskProblem.ServerDown, KioskTone.Bad, KioskSound.Denied, "The server is not answering")]
    public void Problems_say_why_nothing_was_recorded(KioskProblem problem, KioskTone tone, KioskSound sound, string headline)
    {
        var card = KioskCard.For(problem, null, AppLanguage.English);

        Assert.Equal((tone, sound, headline), (card.Tone, card.Sound, card.Headline));
        Assert.NotEmpty(card.Notes);
        Assert.Null(card.Direction);
    }

    [Fact]
    public void Errors_are_sorted_into_problems()
    {
        Assert.Equal(KioskProblem.NotServerPc, KioskErrors.Classify(new GymApiException(HttpStatusCode.Forbidden, "local_only", "Local only.")));
        Assert.Equal(KioskProblem.NotAllowed, KioskErrors.Classify(new GymApiException(HttpStatusCode.Forbidden, "forbidden", "No.")));
        Assert.Equal(KioskProblem.ServerDown, KioskErrors.Classify(new HttpRequestException("refused")));
        Assert.Equal(KioskProblem.ServerDown, KioskErrors.Classify(new TaskCanceledException()));
        Assert.Equal(KioskProblem.Failed, KioskErrors.Classify(new GymApiException(HttpStatusCode.BadRequest, "validation", "Bad.")));
        Assert.True(KioskErrors.IsExpected(new HttpRequestException("refused")));
        Assert.False(KioskErrors.IsExpected(new InvalidOperationException("a bug")));
    }

    // Durations

    [Theory]
    [InlineData(0, "0 min", "0 دقيقة")]
    [InlineData(1, "1 min", "دقيقة واحدة")]
    [InlineData(2, "2 min", "دقيقتان")]
    [InlineData(5, "5 min", "5 دقائق")]
    [InlineData(25, "25 min", "25 دقيقة")]
    [InlineData(60, "1 h", "ساعة واحدة")]
    [InlineData(125, "2 h 5 min", "ساعتان و5 دقائق")]
    [InlineData(520, "8 h 40 min", "8 ساعات و40 دقيقة")]
    [InlineData(660, "11 h", "11 ساعة")]
    public void Durations_in_English_and_Arabic(int minutes, string english, string arabic)
    {
        Assert.Equal(english, KioskFormat.Duration(minutes, AppLanguage.English));
        Assert.Equal(arabic, KioskFormat.Duration(minutes, AppLanguage.Arabic));
    }

    [Fact]
    public void A_shift_reads_left_to_right()
    {
        Assert.Equal("17:30–23:00", KioskFormat.ShiftRange(new TimeOnly(17, 30), new TimeOnly(23, 0)));
    }

    // Who is in now

    [Fact]
    public void Who_is_in_is_each_person_whose_latest_punch_is_an_in_newest_first()
    {
        var who = new WhoIsIn();
        who.Load(new AttendanceTodayDto(Today, 2, [Punch(3, 13, 0, PunchDirection.In), Punch(2, 12, 0, PunchDirection.Out), Punch(2, 7, 5, PunchDirection.In), Punch(1, 7, 2, PunchDirection.In)]));

        Assert.Equal(new[] { 3, 1 }, who.Present.Select(p => p.StaffId));
        Assert.Equal(2, who.Count);
    }

    [Fact]
    public void Everyone_in_is_listed_also_on_a_busy_day()
    {
        // 30 people came in this morning, 10 of them left again: 40 punches, all in today's list.
        var punches = Enumerable.Range(1, 30).Select(s => Punch(s, 7, s, PunchDirection.In))
            .Concat(Enumerable.Range(1, 10).Select(s => Punch(s, 15, s, PunchDirection.Out)))
            .OrderByDescending(p => p.At)
            .ToList();
        var who = new WhoIsIn();
        who.Load(new AttendanceTodayDto(Today, 20, punches));

        Assert.Equal(20, who.Count);
        Assert.Equal(Enumerable.Range(11, 20).Reverse(), who.Present.Select(p => p.StaffId));
    }

    [Fact]
    public void New_punches_update_the_list_once()
    {
        var who = new WhoIsIn();
        who.Load(new AttendanceTodayDto(Today, 1, [Punch(1, 7, 2, PunchDirection.In)]));

        Assert.True(who.Apply(Punch(4, 8, 0, PunchDirection.In)));
        Assert.False(who.Apply(Punch(4, 8, 0, PunchDirection.In))); // the same punch again (live event after the kiosk's own)
        Assert.Equal(new[] { 4, 1 }, who.Present.Select(p => p.StaffId));

        Assert.True(who.Apply(Punch(1, 15, 5, PunchDirection.Out)));
        Assert.False(who.Apply(Punch(1, 7, 2, PunchDirection.In))); // older than what is known
        Assert.Equal(new[] { 4 }, who.Present.Select(p => p.StaffId));

        var yesterday = Punch(5, 9, 0, PunchDirection.In) with { At = DateTime.Today.AddDays(-1).AddHours(9).ToUniversalTime() };
        Assert.False(who.Apply(yesterday));
    }

    // Camera sightings

    [Fact]
    public void The_camera_punches_a_card_once_while_it_stays_in_view()
    {
        var debouncer = new KioskScanDebouncer();
        var t = new DateTime(2026, 12, 4, 7, 0, 0, DateTimeKind.Utc);

        Assert.True(debouncer.ShouldPunch(Card, t));
        Assert.False(debouncer.ShouldPunch(Card, t.AddSeconds(3)));
        Assert.False(debouncer.ShouldPunch(Card.ToLowerInvariant(), t.AddSeconds(7))); // still in view: each sighting restarts the wait
        Assert.True(debouncer.ShouldPunch("TFS-STAFF0000000000000000004", t.AddSeconds(8)));
        Assert.True(debouncer.ShouldPunch(Card, t.AddSeconds(13)));
    }

    // Sounds

    [Theory]
    [InlineData(KioskSound.Ok)]
    [InlineData(KioskSound.Warning)]
    [InlineData(KioskSound.Denied)]
    public void Each_sound_is_a_short_PCM_wave(KioskSound sound)
    {
        var wav = KioskSounds.Wav(sound);

        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal("WAVE"u8.ToArray(), wav[8..12]);
        Assert.Equal(KioskSounds.SampleRate, BitConverter.ToInt32(wav, 24));
        var seconds = BitConverter.ToInt32(wav, 40) / 2.0 / KioskSounds.SampleRate;
        Assert.InRange(seconds, 0.2, 0.7);
        Assert.Empty(KioskSounds.Wav(KioskSound.None));
    }

    // The fingerprint reader

    [Fact]
    public async Task A_finger_that_matches_punches_with_its_template_id()
    {
        var reader = new FakeReader(FingerprintReaderState.Ready, matchId: 42);
        long? seen = -1;
        await using var loop = new FingerprintScanLoop(reader, _ => Task.FromResult<IReadOnlyList<FingerprintTemplateDto>>([Template(42)]), id =>
        {
            seen = id;
            return Task.CompletedTask;
        });

        Assert.True(await loop.ScanOnceAsync(CancellationToken.None));
        Assert.Equal(42L, seen);

        reader.MatchId = null;
        Assert.True(await loop.ScanOnceAsync(CancellationToken.None));
        Assert.Null(seen);
    }

    [Fact]
    public async Task Without_a_reader_the_loop_only_waits()
    {
        var called = false;
        await using var loop = new FingerprintScanLoop(
            NotConnectedFingerprintReader.Instance, _ => Task.FromResult<IReadOnlyList<FingerprintTemplateDto>>([]), _ =>
            {
                called = true;
                return Task.CompletedTask;
            });

        Assert.False(await loop.ScanOnceAsync(CancellationToken.None));
        loop.Start();
        Assert.True(loop.IsRunning);
        await loop.StopAsync();
        Assert.False(loop.IsRunning);
        Assert.False(called);
    }

    private static DateTime At(int hour, int minute) => Today.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Local).ToUniversalTime();

    private static PunchDto Punch(int staffId, int hour, int minute, PunchDirection direction) =>
        new(staffId * 100 + hour, staffId, "Staff " + staffId, At(hour, minute), direction, PunchMethod.QrCard, "Reception 1");

    private static PunchResultDto Result(
        PunchDirection direction, DateTime at, PunchOutcome outcome = PunchOutcome.Recorded, int late = 0, int early = 0, int overtime = 0, int worked = 0) =>
        new(
            outcome,
            new PunchDto(1, 2, "سارة منصور", at, direction, PunchMethod.QrCard, "Reception 1"),
            2,
            "سارة منصور",
            "Receptionist",
            "موظف استقبال",
            new TimeOnly(7, 0),
            new TimeOnly(15, 0),
            late,
            early,
            overtime,
            worked);

    private static FingerprintTemplateDto Template(long id) => new(id, FingerprintOwner.Staff, 2, null, FingerPosition.RightIndex, "sample", [1, 2, 3]);

    private sealed class FakeReader(FingerprintReaderState state, long? matchId) : IFingerprintReader
    {
        public long? MatchId { get; set; } = matchId;

        public string Name => "Fake";

        public FingerprintReaderState State => state;

        public event EventHandler<FingerprintReaderState>? StateChanged
        {
            add { }
            remove { }
        }

        public Task<FingerprintCapture?> CaptureAsync(CancellationToken ct = default) =>
            Task.FromResult<FingerprintCapture?>(new FingerprintCapture("sample", [1, 2, 3], 90));

        public Task<FingerprintEnrollment> EnrollAsync(IProgress<int>? progress = null, CancellationToken ct = default) =>
            Task.FromResult(new FingerprintEnrollment("sample", [1, 2, 3], "Fake"));

        public FingerprintMatch? Identify(FingerprintCapture capture, IReadOnlyList<FingerprintTemplateDto> templates) =>
            MatchId is { } id && templates.FirstOrDefault(t => t.Id == id) is { } template ? new FingerprintMatch(template, 80) : null;

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
