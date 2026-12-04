using System.Globalization;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Client.Sample;

/// <summary>
/// The HR sample data (H1), built after the rest (its own random numbers, so the older sample data stays the same).
/// Months: the month before last is paid, last month is a full draft to review, this month runs up to today.
/// </summary>
public sealed partial class SampleGymApi
{
    private void SeedHr()
    {
        var random = new Random(20261204);
        var admin = staff[0];
        var created = At(Today.AddDays(-400), 9, 0);
        var m0 = FirstOfMonth(Today);
        var m1 = m0.AddMonths(-1);
        var m2 = m0.AddMonths(-2);

        // The owner's shifts: trainers in 3, everyone else in 2 (gym open 07:00-23:00).
        workShifts.AddRange(
        [
            new(1, "Trainers – morning", "المدربون – صباحي", ShiftGroup.Trainers, new(7, 0), new(12, 0), 1, true),
            new(2, "Trainers – midday", "المدربون – ظهري", ShiftGroup.Trainers, new(12, 0), new(17, 30), 2, true),
            new(3, "Trainers – evening", "المدربون – مسائي", ShiftGroup.Trainers, new(17, 30), new(23, 0), 3, true),
            new(4, "Staff – morning", "الموظفون – صباحي", ShiftGroup.Staff, new(7, 0), new(15, 0), 4, true),
            new(5, "Staff – evening", "الموظفون – مسائي", ShiftGroup.Staff, new(15, 0), new(23, 0), 5, true),
        ]);

        // The 11 positions (the 4 old staff types + the 8 new jobs; Trainer is both). The barista's salary is not set yet.
        (string Code, string En, string Ar, StaffType Type, ShiftGroup Group, decimal Salary, int Hours, decimal Multiplier)[] seeded =
        [
            (PositionCodes.Administrator, "Administrator", "إداري", StaffType.Admin, ShiftGroup.Staff, 400m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Receptionist, "Receptionist", "موظف استقبال", StaffType.Reception, ShiftGroup.Staff, 180m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Cashier, "Cashier", "كاشير", StaffType.Cashier, ShiftGroup.Staff, 180m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Trainer, "Trainer", "مدرب", StaffType.ClubTrainer, ShiftGroup.Trainers, 250m, HrDefaults.MonthlyHoursTrainers, 1m),
            (PositionCodes.HeadTrainer, "Head trainer", "مدرب رئيسي", StaffType.ClubTrainer, ShiftGroup.Trainers, 350m, HrDefaults.MonthlyHoursTrainers, 1.5m),
            (PositionCodes.Supervisor, "Supervisor", "مشرف", StaffType.Other, ShiftGroup.Staff, 300m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Cleaning, "Cleaning", "عامل نظافة", StaffType.Other, ShiftGroup.Staff, 120m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Bar, "Bar", "بار", StaffType.Other, ShiftGroup.Staff, 150m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Chef, "Chef", "شيف", StaffType.Other, ShiftGroup.Staff, 220m, HrDefaults.MonthlyHoursStaff, 1.25m),
            (PositionCodes.Barista, "Barista", "باريستا", StaffType.Other, ShiftGroup.Staff, 0m, HrDefaults.MonthlyHoursStaff, 1m),
            (PositionCodes.Waiter, "Waiter", "نادل", StaffType.Other, ShiftGroup.Staff, 130m, HrDefaults.MonthlyHoursStaff, 1m),
        ];
        var termsFrom = m0.AddMonths(-12);
        for (var i = 0; i < seeded.Length; i++)
        {
            var p = seeded[i];
            positions.Add(new PositionRow(i + 1, p.Code, p.En, p.Ar, p.Type, p.Group, i + 1, true));
            positionTerms.Add(new PositionTermsDto(
                NextId(), i + 1, termsFrom, p.Salary, Currency.Usd, p.Hours, p.Multiplier, HrDefaults.AnnualLeaveDays, admin.FullName, At(termsFrom, 10, 0)));
        }

        // A raise for the receptionists from this month, and the cleaners' new salary from next month.
        positionTerms.Add(new PositionTermsDto(
            NextId(), 2, m0, 200m, Currency.Usd, HrDefaults.MonthlyHoursStaff, 1m, HrDefaults.AnnualLeaveDays, admin.FullName, At(m0.AddDays(-3), 11, 0)));
        positionTerms.Add(new PositionTermsDto(
            NextId(), 7, m0.AddMonths(1), 130m, Currency.Usd, HrDefaults.MonthlyHoursStaff, 1m, HrDefaults.AnnualLeaveDays, admin.FullName, At(m0, 9, 30)));

        // The new staff (no logins), after the 9 of the older sample.
        staff.AddRange(
        [
            new(10, "نادر سليمان", "0944000010", StaffType.ClubTrainer, true, null, null, false, created, null),
            new(11, "ليلى عثمان", "0944000011", StaffType.Other, true, null, null, false, created, null),
            new(12, "محمود الحسين", "0944000012", StaffType.Other, true, null, null, false, created, null),
            new(13, "سمير الخطيب", "0944000013", StaffType.Other, true, null, null, false, created, null),
            new(14, "جورج نعمة", "0944000014", StaffType.Other, true, null, null, false, created, null),
            new(15, "رهف قاسم", "0944000015", StaffType.Other, true, null, null, false, created, null),
            new(16, "علاء ديب", "0944000016", StaffType.Other, true, null, null, false, At(m1.AddDays(11), 9, 0), null),
            new(17, "زياد عيسى", "0944000017", StaffType.Other, true, null, null, false, created, null),
        ]);

        // The head trainer is rated like the club trainers.
        for (var back = 0; back < 3; back++)
        {
            var month = FirstOfMonth(Today.AddMonths(-back));
            ratings.Add(new RatingDto(
                NextId(), 10, "نادر سليمان", month.Year, month.Month, back == 1 ? 4 : 5, back == 0 ? "قيادة ممتازة لفريق المدربين" : null, admin.FullName,
                At(month, 12, 0)));
        }

        // Position, weekly shift, day off, national number, QR card. Trainers on the 3 trainer shifts, the others on the 2 staff shifts.
        (int Staff, int Position, int Shift, DayOfWeek Off, string? NationalNo, bool Card)[] jobs =
        [
            (1, 1, 4, DayOfWeek.Friday, "01020011223", true),
            (2, 2, 4, DayOfWeek.Friday, "01020022334", true),
            (3, 2, 5, DayOfWeek.Saturday, "01020033445", true),
            (4, 3, 4, DayOfWeek.Friday, "01020044556", true),
            (5, 3, 5, DayOfWeek.Saturday, "01020055667", true),
            (6, 4, 1, DayOfWeek.Friday, "01020066778", true),
            (7, 4, 2, DayOfWeek.Saturday, "01020077889", true),
            (8, 4, 3, DayOfWeek.Sunday, "01020088990", true),
            (9, 2, 5, DayOfWeek.Saturday, "01020099001", false),
            (10, 5, 1, DayOfWeek.Friday, "01020010112", true),
            (11, 6, 5, DayOfWeek.Friday, "01020011124", true),
            (12, 7, 4, DayOfWeek.Friday, "01020012135", true),
            (13, 7, 5, DayOfWeek.Saturday, null, true),
            (14, 9, 4, DayOfWeek.Friday, "01020014157", true),
            (15, 10, 5, DayOfWeek.Saturday, "01020015168", false),
            (16, 11, 5, DayOfWeek.Sunday, "01020016179", true),
            (17, 8, 4, DayOfWeek.Saturday, "01020017180", true),
        ];
        foreach (var job in jobs)
        {
            var person = Staff(job.Staff);
            employees[job.Staff] = new EmployeeRow
            {
                StaffId = job.Staff,
                PositionId = job.Position,
                ShiftId = job.Shift,
                DayOff = job.Off,
                NationalNo = job.NationalNo,
                HiredOn = DateOnly.FromDateTime(person.CreatedAt.ToLocalTime()),
                CardCode = job.Card ? StaffCardCode.Prefix + "STAFF" + job.Staff.ToString("D19", CultureInfo.InvariantCulture) : null,
            };
            staff[staff.IndexOf(person)] = person with { PositionId = job.Position };
        }

        employees[9].EndedOn = Today.AddDays(-85);
        void Pay(int staffId, decimal allowance, decimal? multiplier, int extraDays, string? note)
        {
            var e = employees[staffId];
            (e.Allowance, e.OvertimeMultiplier, e.ExtraLeaveDays, e.PayNote) = (allowance, multiplier, extraDays, note);
            (e.PayUpdatedBy, e.PayUpdatedAt) = (admin.FullName, At(m2.AddDays(2), 12, 0));
        }

        Pay(10, 50m, null, 0, "بدل مدرب رئيسي");
        Pay(11, 30m, null, 0, "بدل مواصلات");
        Pay(4, 0m, 1.25m, 0, "ساعات إضافية بمعامل 1.25");
        Pay(6, 0m, null, 3, "أيام إجازة إضافية لأقدميته");

        // Fingerprints: four staff and two members (random templates; the reader model is not confirmed yet).
        void Finger(int? staffId, Guid? memberId, FingerPosition finger)
        {
            var template = new byte[512];
            random.NextBytes(template);
            fingerprints.Add(new FingerprintRow
            {
                Id = NextId(),
                Owner = staffId is null ? FingerprintOwner.Member : FingerprintOwner.Staff,
                StaffId = staffId,
                MemberId = memberId,
                Finger = finger,
                Format = "sample",
                Template = template,
                Device = "Sample reader",
                EnrolledAt = At(Today.AddDays(-20), 10, 0),
                EnrolledBy = admin.FullName,
            });
        }

        Finger(1, null, FingerPosition.RightIndex);
        Finger(1, null, FingerPosition.LeftIndex);
        Finger(2, null, FingerPosition.RightIndex);
        Finger(4, null, FingerPosition.RightThumb);
        Finger(4, null, FingerPosition.RightIndex);
        Finger(10, null, FingerPosition.RightIndex);
        Finger(10, null, FingerPosition.RightMiddle);
        Finger(null, members[0].Id, FingerPosition.RightIndex);
        Finger(null, members[6].Id, FingerPosition.RightThumb);
        Finger(null, members[6].Id, FingerPosition.LeftThumb);

        // Leave of every type (Fadi's sick leave has a photo of the report; Hiba's annual leave is still ahead).
        void AddLeave(int staffId, LeaveType type, DateOnly from, DateOnly to, string? reason, bool photo = false)
        {
            var leave = NewLeave(NextId(), new SaveLeaveRequest(staffId, type, from, to, reason), admin.FullName, At(from.AddDays(-2), 10, 0));
            leaves.Add(photo ? leave with { HasAttachment = true } : leave);
        }

        var ziadUnpaid = WorkDay(17, m1.AddDays(18));
        AddLeave(11, LeaveType.Annual, WorkDay(11, m2.AddDays(13)), WorkDay(11, m2.AddDays(13)).AddDays(1), "إجازة سنوية");
        AddLeave(7, LeaveType.Sick, WorkDay(7, m1.AddDays(2)), WorkDay(7, m1.AddDays(2)).AddDays(1), "إنفلونزا", photo: true);
        AddLeave(17, LeaveType.Unpaid, ziadUnpaid, ziadUnpaid, "ظرف شخصي");
        AddLeave(2, LeaveType.Annual, m1.AddDays(25), m1.AddDays(27), "سفر عائلي");
        AddLeave(5, LeaveType.Annual, Today.AddDays(5), Today.AddDays(6), null);

        // Changes of single days: Sara and Rana swap shifts, Mahmoud gets an extra day off.
        scheduleOverrides[(2, Today.AddDays(2))] = new ScheduleOverride(5, false, "تبديل مع رنا");
        scheduleOverrides[(3, Today.AddDays(2))] = new ScheduleOverride(4, false, "تبديل مع سارة");
        scheduleOverrides[(12, Today.AddDays(3))] = new ScheduleOverride(null, true, "يوم بدل عطلة");

        // The day of a staff member on or after (or before, step -1) a date that he works.
        DateOnly WorkDay(int staffId, DateOnly near, int step = 1)
        {
            var e = employees[staffId];
            var day = near;
            while (PlanOn(e, day).Shift is null || LeaveOn(staffId, day) is not null || !IsEmployed(e, day))
            {
                day = day.AddDays(step);
            }

            return day;
        }

        var mahmoudAbsent = WorkDay(12, m1.AddDays(9));
        var mahmoudAbsentAgain = WorkDay(12, m1.AddDays(23));
        var ranaAbsent = WorkDay(3, m1.AddDays(17));
        var alaaAbsent = WorkDay(16, Today.AddDays(-2), -1);
        var absent = new HashSet<(int, DateOnly)> { (12, mahmoudAbsent), (12, mahmoudAbsentAgain), (3, ranaAbsent), (16, alaaAbsent) };
        var late = new HashSet<(int, DateOnly)>
        {
            (3, WorkDay(3, m1.AddDays(2))), (3, WorkDay(3, m1.AddDays(7))), (3, WorkDay(3, m1.AddDays(13))), (3, WorkDay(3, m1.AddDays(21))),
            (12, WorkDay(12, m2.AddDays(4))), (12, WorkDay(12, m2.AddDays(11))), (12, WorkDay(12, m2.AddDays(17))), (16, WorkDay(16, m1.AddDays(15))),
        };
        var ziadDay = WorkDay(17, m1.AddDays(12));
        var missingOut = new HashSet<(int, DateOnly)> { (13, WorkDay(13, m1.AddDays(5))), (17, ziadDay) };
        var hibaEarly = WorkDay(5, m1.AddDays(16));
        var chefDay = WorkDay(14, m1.AddDays(19));
        var samirDay = WorkDay(13, m1.AddDays(11));
        var fadiDay = WorkDay(7, m1.AddDays(20));
        var mayaDay = WorkDay(8, Today.AddDays(-1), -1);
        var ahmadDay = WorkDay(4, m1.AddDays(7));
        var stayed = new Dictionary<(int, DateOnly), int> { [(14, chefDay)] = 120, [(13, samirDay)] = 45, [(7, fadiDay)] = 40, [(8, mayaDay)] = 20 };

        PunchMethod MethodOf(int staffId) =>
            fingerprints.Any(f => f.StaffId == staffId) ? PunchMethod.Fingerprint
            : employees[staffId].CardCode is null ? PunchMethod.IdCard
            : PunchMethod.QrCard;
        PunchRow SeedPunch(int staffId, DateTime at, bool voided = false)
        {
            var row = new PunchRow
            {
                Id = NextId(), StaffId = staffId, At = at, Method = MethodOf(staffId), Station = staffId % 2 == 0 ? "Reception 1" : "Admin desk", Voided = voided,
            };
            punches.Add(row);
            return row;
        }

        // Three months of punches, at the shift times (whole minutes), with the cases above.
        foreach (var e in employees.Values.Where(e => Staff(e.StaffId).IsActive).OrderBy(e => e.StaffId).ToList())
        {
            for (var day = m2; day <= Today; day = day.AddDays(1))
            {
                var key = (e.StaffId, day);
                if (!IsEmployed(e, day) || absent.Contains(key) || LeaveOn(e.StaffId, day) is not null || PlanOn(e, day).Shift is not { } shift)
                {
                    continue;
                }

                var inAt = AtTime(day, shift.Start);
                if (late.Contains(key))
                {
                    inAt = inAt.AddMinutes(15 + random.Next(25));
                }
                else if (key == (4, ahmadDay))
                {
                    inAt = inAt.AddMinutes(-20);
                }
                else if (day == Today)
                {
                    inAt = inAt.AddMinutes(e.StaffId % 4);
                }

                SeedPunch(e.StaffId, inAt);
                if (day == Today || missingOut.Contains(key))
                {
                    continue;
                }

                var outAt = AtTime(day, shift.End);
                if (stayed.TryGetValue(key, out var after))
                {
                    outAt = outAt.AddMinutes(after);
                }
                else if (key == (5, hibaEarly))
                {
                    outAt = outAt.AddMinutes(-25);
                }

                SeedPunch(e.StaffId, outAt);
            }
        }

        // The head trainer covered a morning on his day off (asked beforehand).
        var naderDay = m1.AddDays(19);
        while (naderDay.DayOfWeek != DayOfWeek.Friday)
        {
            naderDay = naderDay.AddDays(1);
        }

        SeedPunch(10, AtTime(naderDay, new TimeOnly(7, 0)));
        SeedPunch(10, AtTime(naderDay, new TimeOnly(12, 0)));

        // Corrections: Ziad's missing out added, Sara's late scan moved (the reader was down), Hiba's double scan removed.
        const string ziadNote = "نسي تسجيل الخروج، أكد المشرف خروجه الساعة 15:00";
        var ziadOut = new PunchRow
        {
            Id = NextId(), StaffId = 17, At = AtTime(ziadDay, new TimeOnly(15, 0)), Method = PunchMethod.Manual, Station = "Admin", IsManual = true,
            Note = ziadNote, EnteredBy = admin.FullName,
        };
        punches.Add(ziadOut);
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), ziadOut.Id, 17, StaffName(17), PunchCorrectionAction.Added, null, ziadOut.At, ziadNote, admin.FullName, At(ziadDay.AddDays(1), 10, 0)));

        var saraDay = WorkDay(2, m1.AddDays(4));
        var saraIn = punches.First(p => p.StaffId == 2 && LocalDay(p.At) == saraDay);
        const string saraNote = "تعطل القارئ صباحاً، وصلت في الموعد";
        saraIn.Note = saraNote;
        saraIn.EnteredBy = admin.FullName;
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), saraIn.Id, 2, StaffName(2), PunchCorrectionAction.Moved, saraIn.At.AddMinutes(40), saraIn.At, saraNote, admin.FullName,
            At(saraDay, 12, 0)));

        var hibaDay = WorkDay(5, m1.AddDays(8));
        var doubleScan = SeedPunch(5, AtTime(hibaDay, new TimeOnly(18, 30)), voided: true);
        punchCorrections.Add(new PunchCorrectionDto(
            NextId(), doubleScan.Id, 5, StaffName(5), PunchCorrectionAction.Removed, doubleScan.At, null, "مسح مكرر بالخطأ", admin.FullName, At(hibaDay, 19, 0)));
        punchIndex = null;

        // Overtime: asked beforehand (the chef's event, the head trainer's day off, the supervisor tomorrow), approved
        // afterwards (Samir's cleaning, Ahmad's early delivery), waiting (Fadi, Maya).
        void Request(int staffId, DateOnly day, TimeOnly from, TimeOnly to, string note) =>
            overtimeRequests.Add(new OvertimeRequestDto(NextId(), staffId, StaffName(staffId), day, from, to, note, admin.FullName, At(day.AddDays(-1), 18, 0)));
        void Approve(int staffId, DateOnly day, int minutes, string note) =>
            overtimeApprovals[(staffId, day)] = new OvertimeApproval(minutes, note, admin.FullName, At(day.AddDays(1), 11, 0));

        Request(14, chefDay, new TimeOnly(15, 0), new TimeOnly(17, 0), "حفل خاص: تحضير الطعام");
        Request(10, naderDay, new TimeOnly(7, 0), new TimeOnly(12, 0), "تغطية حصص سامر");
        Request(11, Today.AddDays(1), new TimeOnly(23, 0), new TimeOnly(23, 30), "جرد آخر الشهر");
        Approve(13, samirDay, 45, "تنظيف بعد الحفل");
        Approve(4, ahmadDay, 20, "استلام البضاعة باكراً");

        // Absences: one unjustified (reviewed), one justified, two not reviewed yet.
        absenceReviews[(12, mahmoudAbsent)] = new AbsenceReview(false, "لم يبلغ مسبقاً", admin.FullName, At(mahmoudAbsent.AddDays(1), 10, 0));
        absenceReviews[(3, ranaAbsent)] = new AbsenceReview(true, "ظرف عائلي طارئ", admin.FullName, At(ranaAbsent.AddDays(1), 10, 0));

        // The penalties ladder: Mahmoud is at the second warning (next: deduction), Rana got a warning, Wael was dismissed.
        void Penalty(int staffId, PenaltyStep step, DateOnly date, string reason, decimal? amount = null) =>
            penalties.Add(NewPenalty(employees[staffId], new CreatePenaltyRequest(staffId, step, date, reason, amount), admin.FullName, At(date, 13, 0)));

        Penalty(9, PenaltyStep.Warning, Today.AddDays(-200), "فرق في صندوق الاستقبال");
        Penalty(9, PenaltyStep.SecondWarning, Today.AddDays(-160), "فرق في صندوق الاستقبال مرة ثانية");
        Penalty(9, PenaltyStep.Deduction, Today.AddDays(-130), "فرق نقدي متكرر", 20m);
        Penalty(9, PenaltyStep.FinalWarning, Today.AddDays(-110), "إنذار نهائي");
        Penalty(9, PenaltyStep.Dismissal, Today.AddDays(-85), "تكرار الفروقات النقدية");
        Penalty(12, PenaltyStep.Warning, WorkDay(12, m2.AddDays(19)), "تأخر ثلاث مرات هذا الشهر");
        Penalty(12, PenaltyStep.SecondWarning, mahmoudAbsent.AddDays(1), "غياب بدون إبلاغ");
        Penalty(3, PenaltyStep.Warning, m1.AddDays(15), "تأخر متكرر عن بداية الوردية");

        // One-off bonuses and deductions.
        void Adjust(int staffId, DateOnly month, PayAdjustmentKind kind, decimal amount, string reason) =>
            payAdjustments.Add(new PayAdjustmentDto(
                NextId(), staffId, StaffName(staffId), month.Year, month.Month, kind, amount, Currency.Usd, reason, admin.FullName, At(month.AddDays(20), 12, 0)));

        Adjust(10, m2, PayAdjustmentKind.Bonus, 30m, "إدارة تحدي الصيف");
        Adjust(14, m1, PayAdjustmentKind.Bonus, 25m, "مكافأة تحضير الحفل");
        Adjust(2, m1, PayAdjustmentKind.Bonus, 15m, "تقييم ممتاز من المشتركين");
        Adjust(4, m1, PayAdjustmentKind.Deduction, 5m, "نقص في صندوق الكافتيريا");

        // Expense categories and three months of expenses.
        (string Code, string En, string Ar)[] categoryNames =
        [
            (ExpenseCategoryCodes.Salaries, "Salaries", "رواتب"),
            (ExpenseCategoryCodes.Wages, "Wages", "أجور"),
            (ExpenseCategoryCodes.Maintenance, "Maintenance", "صيانة"),
            (ExpenseCategoryCodes.RawMaterials, "Raw materials", "مواد أولية"),
            (ExpenseCategoryCodes.Rent, "Rent", "إيجار"),
            (ExpenseCategoryCodes.ElectricityFuel, "Electricity & fuel", "كهرباء ومحروقات"),
            (ExpenseCategoryCodes.Other, "Other", "أخرى"),
        ];
        for (var i = 0; i < categoryNames.Length; i++)
        {
            expenseCategories.Add(new ExpenseCategoryDto(i + 1, categoryNames[i].Code, categoryNames[i].En, categoryNames[i].Ar, i + 1, true));
        }

        void Spend(string code, DateOnly day, decimal amount, string note)
        {
            if (day > Today)
            {
                return;
            }

            var category = expenseCategories.First(c => c.Code == code);
            expenses.Add(new ExpenseDto(NextId(), category.Id, category.NameEn, category.NameAr, day, amount, Currency.Usd, note, admin.FullName, At(day, 18, 0)));
        }

        foreach (var month in new[] { m2, m1, m0 })
        {
            Spend(ExpenseCategoryCodes.Rent, month, 600m, "إيجار الصالة");
            Spend(ExpenseCategoryCodes.RawMaterials, month.AddDays(1), 55m, "بن 5 كغ");
            Spend(ExpenseCategoryCodes.ElectricityFuel, month.AddDays(2), 95m, "مازوت للمولدة 100 ليتر");
            Spend(ExpenseCategoryCodes.Other, month.AddDays(4), 20m, "اشتراك الإنترنت");
            Spend(ExpenseCategoryCodes.RawMaterials, month.AddDays(8), 38m, "حليب وفواكه للمخفوقات");
            Spend(ExpenseCategoryCodes.RawMaterials, month.AddDays(11), 25m, "مواد تنظيف");
            Spend(ExpenseCategoryCodes.RawMaterials, month.AddDays(15), 42m, "حليب وفواكه للمخفوقات");
            Spend(ExpenseCategoryCodes.ElectricityFuel, month.AddDays(16), 110m, "مازوت للمولدة 115 ليتر");
            Spend(ExpenseCategoryCodes.ElectricityFuel, month.AddDays(24), 45m, "فاتورة الكهرباء");
        }

        Spend(ExpenseCategoryCodes.Maintenance, m2.AddDays(7), 85m, "تبديل سير جهاز المشي");
        Spend(ExpenseCategoryCodes.Wages, m2.AddDays(20), 25m, "سباك");
        Spend(ExpenseCategoryCodes.Maintenance, m1.AddDays(12), 60m, "صيانة المكيف");
        Spend(ExpenseCategoryCodes.Wages, m1.AddDays(14), 40m, "دهان (يومان)");
        Spend(ExpenseCategoryCodes.Maintenance, m0.AddDays(1), 35m, "بكرة جهاز الكابل");

        // The month before last is paid (its Salaries expense on the 1st of last month); last month waits for review.
        PayMonth(m2.Year, m2.Month, m1, null, admin.FullName, At(m1, 12, 0));
    }
}
