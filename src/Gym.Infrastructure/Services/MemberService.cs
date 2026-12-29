namespace Gym.Infrastructure.Services;

/// <summary>Members, their subscriptions, QR codes, photos and private trainer links.</summary>
public sealed class MemberService(GymDbContext db, GymClock clock, SettingsService settings, ExchangeRateService rates)
{
    public const int MaxPrivateServiceMonths = PrivateTrainingRules.MaxMonths;

    private readonly CashBook book = new(db, clock);

    public Task<MemberDto> CreateAsync(CreateMemberRequest request, int staffId, CancellationToken ct = default) =>
        CreateAsync(request, staffId, null, null, null, ct);

    /// <summary>
    /// A new member. A station gives the member's id and QR code itself (<paramref name="id"/>, <paramref name="qrCode"/>):
    /// the QR works at once, also offline; the member number comes from the server.
    /// </summary>
    /// <param name="price">The plan price a station charged offline (kept; otherwise the plan's price now).</param>
    public async Task<MemberDto> CreateAsync(CreateMemberRequest request, int staffId, Guid? id, string? qrCode, PinnedPrice? price, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = clock.UtcNow;
        var code = MemberQrCode.Normalize(qrCode);
        var member = new Member
        {
            Id = id ?? Guid.CreateVersion7(),
            Type = Guard.Defined(request.Type, "Member type"),
            QrCode = MemberQrCode.IsWellFormed(code) ? code : MemberQrCode.Generate(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        ApplyDetails(member, request.FirstName, request.LastName, request.FatherName, request.MotherName,
            request.BirthDate, request.BirthPlace, request.NationalNo, request.Phone, request.Notes);
        await EnsureNationalNoFreeAsync(member.NationalNo, member.Id, ct);

        if (request.PrivateTrainerId is { } trainerId)
        {
            member.LinkToPrivateTrainer(await FindAsync(trainerId, ct));
        }

        await using var transaction = await Transactions.BeginAsync(db, ct);
        db.Members.Add(member);
        await CustomFieldValues.ApplyToMemberAsync(db, member.Id, request.Fields, ct);
        Subscription? first = null;
        if (request.PlanId is { } planId)
        {
            var plan = await FindActivePlanAsync(planId, ct);
            var (amount, currency) = Price(price, plan.Price, plan.PriceCurrency);
            var payment = await rates.GetDueAsync(amount, currency, request.Payment, ct);
            first = Subscription.Start(member.Id, SubscriptionKind.Membership, plan.Days, amount, null, clock.Today, staffId, now, plan.Id, payment);
            first.PaymentMethodId = await ListService.PaymentMethodOfAsync(db, request.Payment, ct);
            db.Subscriptions.Add(first);
        }

        await db.SaveChangesOrConflictAsync(ct);
        if (first is not null)
        {
            await RecordPaymentAsync(first, request.Payment?.CashBoxId, ct);
        }

        await transaction.CommitAsync(ct);
        return await GetAsync(member.Id, ct);
    }

    public async Task<MemberDto> UpdateAsync(Guid id, UpdateMemberRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var member = await FindAsync(id, ct);
        ApplyDetails(member, request.FirstName, request.LastName, request.FatherName, request.MotherName,
            request.BirthDate, request.BirthPlace, request.NationalNo, request.Phone, request.Notes);
        member.NoMessages = request.NoMessages ?? member.NoMessages;
        var type = Guard.Defined(request.Type, "Member type");
        if (type != member.Type)
        {
            member.ChangeType(type, await db.Members.CountAsync(m => m.PrivateTrainerId == id, ct));
        }

        await EnsureNationalNoFreeAsync(member.NationalNo, id, ct);
        await CustomFieldValues.ApplyToMemberAsync(db, id, request.Fields, ct);
        member.UpdatedAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<MemberDto> GetAsync(Guid id, CancellationToken ct = default)
    {
        var row = await db.Members.AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new
            {
                Member = m,
                Trainer = m.PrivateTrainer,
                MembershipEnd = m.Subscriptions.Where(s => s.Kind == SubscriptionKind.Membership).Max(s => (DateOnly?)s.EndDate),
                ServiceEnd = m.Subscriptions.Where(s => s.Kind == SubscriptionKind.PrivateTraining).Max(s => (DateOnly?)s.EndDate),
                Version = EF.Property<long>(m, Gym.Infrastructure.Sync.SyncTables.RowVersion),
            })
            .FirstOrDefaultAsync(ct) ?? throw NotFound(id);

        var today = clock.Today;
        var threshold = await settings.GetExpiringSoonDaysAsync(ct);
        var m = row.Member;
        return new MemberDto(
            m.Id, m.MemberNo, MemberNumber.Format(m.MemberNo), m.Type,
            m.FirstName, m.FatherName, m.LastName, m.MotherName, m.FullName,
            m.BirthDate, m.BirthPlace, m.NationalNo, m.Phone, m.Notes,
            Dto.PhotoUrl(m.Id, m.PhotoFile), m.QrCode,
            m.PrivateTrainerId, row.Trainer?.FullName,
            Dto.Status(row.MembershipEnd, today, threshold),
            Dto.Status(row.ServiceEnd, today, threshold),
            m.CreatedAt,
            row.Version,
            await db.Fingerprints.AsNoTracking().CountAsync(f => f.MemberId == id, ct),
            m.DeletedAt is { } deletedAt
                ? new DeletedInfoDto(deletedAt, m.DeletedById, m.DeletedById is { } by ? await db.Staff.AsNoTracking().Where(s => s.Id == by).Select(s => s.FullName).FirstOrDefaultAsync(ct) : null, m.DeleteNote)
                : null,
            await CustomFieldValues.OfMemberAsync(db, id, ct),
            (await UnpaidVisitQueries.OfMemberAsync(db, clock, id, row.MembershipEnd, ct)).ToDto(),
            m.NoMessages);
    }

    /// <summary>The members who came after their membership ended and did not renew, most days first.</summary>
    public Task<IReadOnlyList<UnpaidMemberDto>> ListUnpaidVisitsAsync(CancellationToken ct = default) => UnpaidVisitQueries.ListAsync(db, clock, ct);

    /// <summary>
    /// Deletes a member (soft, H2): hidden from searches and refused at check-in; his payments and check-ins stay in the
    /// reports. Audited (with the station). Deleting a deleted member changes nothing (false).
    /// </summary>
    public async Task<bool> DeleteAsync(Guid id, string? note, int staffId, string? station, CancellationToken ct = default)
    {
        var member = await FindAsync(id, ct);
        if (member.IsDeleted)
        {
            return false;
        }

        var now = clock.UtcNow;
        member.DeletedAt = now;
        member.DeletedById = staffId;
        member.DeleteNote = Guard.Optional(note, "Note", Member.DeleteNoteMaxLength);
        member.UpdatedAt = now;
        AuditService.Add(db, now, staffId, AuditActions.MemberDelete, AuditEntities.Member, id.ToString(), station, member.DeleteNote);
        await db.SaveChangesOrConflictAsync(ct);
        return true;
    }

    /// <summary>Brings a deleted member back (H2). Audited. Restoring a member who is not deleted changes nothing (false).</summary>
    public async Task<bool> RestoreAsync(Guid id, int staffId, string? station, CancellationToken ct = default)
    {
        var member = await FindAsync(id, ct);
        if (!member.IsDeleted)
        {
            return false;
        }

        var now = clock.UtcNow;
        member.DeletedAt = null;
        member.DeletedById = null;
        member.DeleteNote = null;
        member.UpdatedAt = now;
        AuditService.Add(db, now, staffId, AuditActions.MemberRestore, AuditEntities.Member, id.ToString(), station, null);
        await db.SaveChangesOrConflictAsync(ct);
        return true;
    }

    /// <param name="deleted">H2: false (default) = the members not deleted; true = only the deleted ones.</param>
    public async Task<PagedResult<MemberSummary>> SearchAsync(
        string? text, SubscriptionStatus? status, MemberType? type, int page, int pageSize, CancellationToken ct = default, bool deleted = false)
    {
        (page, pageSize) = Guard.Paging(page, pageSize);
        var today = clock.Today;
        var threshold = await settings.GetExpiringSoonDaysAsync(ct);

        var query = db.Members.AsNoTracking().Where(m => (m.DeletedAt != null) == deleted).WhereMatches(text, db.IsSqlite);
        if (type is { } memberType)
        {
            query = query.Where(m => m.Type == memberType);
        }

        if (status is { } wanted)
        {
            query = query.WhereMembershipStatus(wanted, today, threshold);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(m => m.MemberNo)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToSummariesAsync(today, threshold, ct);
        return new PagedResult<MemberSummary>(items, total, page, pageSize);
    }

    public async Task<SubscriptionDto> RenewAsync(Guid memberId, int planId, int staffId, CancellationToken ct = default) =>
        await RenewAsync(memberId, planId, null, staffId, ct);

    /// <summary>Renews with a plan, paid in dollars or pounds (<paramref name="payment"/>; null = dollars).</summary>
    public Task<SubscriptionDto> RenewAsync(Guid memberId, int planId, PaymentRequest? payment, int staffId, CancellationToken ct = default) =>
        RenewAsync(memberId, planId, payment, staffId, null, null, null, ct);

    /// <param name="price">The plan price a station charged offline (kept; otherwise the plan's price now).</param>
    /// <param name="startDate">The start day chosen on the screen (<see cref="SubscriptionRules.ResolveRenewalStartDate"/>); null: the rule's.</param>
    /// <param name="station">Where it was made, for the change log.</param>
    public async Task<SubscriptionDto> RenewAsync(
        Guid memberId, int planId, PaymentRequest? payment, int staffId, PinnedPrice? price, DateOnly? startDate, string? station, CancellationToken ct = default)
    {
        var plan = await FindActivePlanAsync(planId, ct);
        var (amount, currency) = Price(price, plan.Price, plan.PriceCurrency);
        var due = await rates.GetDueAsync(amount, currency, payment, ct);
        var method = await ListService.PaymentMethodOfAsync(db, payment, ct);
        return await AddSubscriptionAsync(memberId, SubscriptionKind.Membership, plan.Days, amount, plan.Id, staffId, check: null, due, ct, method, payment?.CashBoxId, startDate, station);
    }

    /// <summary>Buys or renews a private trainer's private training service (months × the fixed monthly fee).</summary>
    public async Task<SubscriptionDto> AddPrivateServiceAsync(Guid trainerId, int months, int staffId, CancellationToken ct = default) =>
        await AddPrivateServiceAsync(trainerId, months, null, staffId, ct);

    /// <summary>The private training service, paid in dollars or pounds (<paramref name="payment"/>; null = dollars).</summary>
    public Task<SubscriptionDto> AddPrivateServiceAsync(Guid trainerId, int months, PaymentRequest? payment, int staffId, CancellationToken ct = default) =>
        AddPrivateServiceAsync(trainerId, months, payment, staffId, null, ct);

    /// <param name="pinned">The price a station charged offline (kept; otherwise months × the fee now).</param>
    public async Task<SubscriptionDto> AddPrivateServiceAsync(
        Guid trainerId, int months, PaymentRequest? payment, int staffId, PinnedPrice? pinned, CancellationToken ct = default)
    {
        Guard.Range(months, "Months", 1, MaxPrivateServiceMonths);
        var current = await settings.GetAsync(ct);
        var (price, currency) = Price(pinned, PrivateTrainingRules.CalculatePrice(months, current.PrivateTrainingMonthlyFee), current.InputCurrency);
        var due = await rates.GetDueAsync(price, currency, payment, ct);
        var method = await ListService.PaymentMethodOfAsync(db, payment, ct);
        return await AddSubscriptionAsync(
            trainerId, SubscriptionKind.PrivateTraining, months, price, null, staffId, PrivateTrainingRules.EnsureCanHaveService, due, ct, method, payment?.CashBoxId);
    }

    /// <summary>The price a station charged offline (checked), or the current one.</summary>
    private static (decimal Amount, Currency Currency) Price(PinnedPrice? pinned, decimal current, Currency currentCurrency) =>
        pinned is { } p ? (CurrencyRules.CheckAmount(p.Price, p.Currency, "Price"), p.Currency) : (current, currentCurrency);

    public async Task<IReadOnlyList<SubscriptionDto>> GetSubscriptionsAsync(Guid memberId, CancellationToken ct = default)
    {
        await EnsureExistsAsync(memberId, ct);
        return await ProjectSubscriptions(db.Subscriptions.AsNoTracking()
                .Where(s => s.MemberId == memberId)
                .OrderByDescending(s => s.StartDate).ThenByDescending(s => s.Id))
            .ToListAsync(ct);
    }

    public Task<QrCodeResponse> ReissueQrCodeAsync(Guid id, CancellationToken ct = default) => ReissueQrCodeAsync(id, null, ct);

    /// <summary>A new QR code: the one a station made (<paramref name="code"/>), or a new random one.</summary>
    public async Task<QrCodeResponse> ReissueQrCodeAsync(Guid id, string? code, CancellationToken ct = default)
    {
        var member = await FindAsync(id, ct);
        var wanted = MemberQrCode.Normalize(code);
        if (MemberQrCode.IsWellFormed(wanted))
        {
            member.QrCode = wanted;
        }
        else
        {
            member.ReissueQrCode();
        }

        member.UpdatedAt = clock.UtcNow;
        await db.SaveChangesOrConflictAsync(ct);
        return new QrCodeResponse(member.QrCode);
    }

    public async Task EnsureExistsAsync(Guid id, CancellationToken ct = default)
    {
        if (!await db.Members.AnyAsync(m => m.Id == id, ct))
        {
            throw NotFound(id);
        }
    }

    /// <summary>Stores the new photo file name and returns the old one (to delete), or null.</summary>
    public async Task<string?> SetPhotoAsync(Guid id, string photoFile, CancellationToken ct = default)
    {
        var member = await FindAsync(id, ct);
        var old = member.PhotoFile;
        member.PhotoFile = photoFile;
        member.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return old;
    }

    public async Task<string?> GetPhotoFileAsync(Guid id, CancellationToken ct = default) =>
        await db.Members.AsNoTracking().Where(m => m.Id == id).Select(m => m.PhotoFile).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<PrivateTrainerDto>> ListPrivateTrainersAsync(CancellationToken ct = default)
    {
        var today = clock.Today;
        var threshold = await settings.GetExpiringSoonDaysAsync(ct);
        var rows = await db.Members.AsNoTracking()
            .Where(m => m.Type == MemberType.PrivateTrainer && m.DeletedAt == null)
            .OrderBy(m => m.FirstName).ThenBy(m => m.LastName).ThenBy(m => m.MemberNo)
            .Select(m => new
            {
                m.Id,
                m.MemberNo,
                m.FirstName,
                m.FatherName,
                m.LastName,
                m.Phone,
                m.PhotoFile,
                ClientCount = m.Clients.Count(c => c.DeletedAt == null),
                MembershipEnd = m.Subscriptions.Where(s => s.Kind == SubscriptionKind.Membership).Max(s => (DateOnly?)s.EndDate),
                ServiceEnd = m.Subscriptions.Where(s => s.Kind == SubscriptionKind.PrivateTraining).Max(s => (DateOnly?)s.EndDate),
            })
            .ToListAsync(ct);

        return rows
            .Select(r => new PrivateTrainerDto(
                r.Id,
                r.MemberNo,
                MemberNumber.Format(r.MemberNo),
                Member.JoinNames(r.FirstName, r.FatherName, r.LastName),
                r.Phone,
                Dto.PhotoUrl(r.Id, r.PhotoFile),
                r.ClientCount,
                Dto.Status(r.MembershipEnd, today, threshold),
                Dto.Status(r.ServiceEnd, today, threshold)))
            .ToList();
    }

    public async Task<IReadOnlyList<MemberSummary>> ListClientsAsync(Guid trainerId, CancellationToken ct = default)
    {
        await EnsureExistsAsync(trainerId, ct);
        var threshold = await settings.GetExpiringSoonDaysAsync(ct);
        return await db.Members.AsNoTracking()
            .Where(m => m.PrivateTrainerId == trainerId && m.DeletedAt == null)
            .OrderBy(m => m.FirstName).ThenBy(m => m.LastName).ThenBy(m => m.MemberNo)
            .ToSummariesAsync(clock.Today, threshold, ct);
    }

    public async Task LinkClientAsync(Guid trainerId, Guid clientId, CancellationToken ct = default)
    {
        var trainer = await FindAsync(trainerId, ct);
        var client = await FindAsync(clientId, ct);
        client.LinkToPrivateTrainer(trainer);
        client.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task UnlinkClientAsync(Guid trainerId, Guid clientId, CancellationToken ct = default)
    {
        var client = await FindAsync(clientId, ct);
        if (client.PrivateTrainerId != trainerId)
        {
            throw new NotFoundException("client_not_linked", "This member is not a client of this private trainer.");
        }

        client.UnlinkPrivateTrainer();
        client.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    /// <param name="length">A membership: the plan's days; the private training service: months.</param>
    private async Task<SubscriptionDto> AddSubscriptionAsync(
        Guid memberId, SubscriptionKind kind, int length, decimal price, int? planId, int staffId, Action<Member>? check, PaymentAmount payment, CancellationToken ct,
        int? paymentMethodId = null, int? cashBoxId = null, DateOnly? chosenStart = null, string? station = null)
    {
        await using var transaction = await Transactions.BeginAsync(db, ct);

        // Lock the member row: two stations renewing at the same moment chain one after the other.
        var member = (Locks.IsPostgres(db)
                ? (await db.Members.FromSql($"SELECT * FROM members WHERE id = {memberId} FOR UPDATE").ToListAsync(ct)).SingleOrDefault()
                : await db.Members.FirstOrDefaultAsync(m => m.Id == memberId, ct))
            ?? throw NotFound(memberId);
        check?.Invoke(member);

        var currentEnd = await db.Subscriptions
            .Where(s => s.MemberId == memberId && s.Kind == kind)
            .MaxAsync(s => (DateOnly?)s.EndDate, ct);
        var now = clock.UtcNow;
        var today = clock.Today;
        DateOnly? start = null;
        if (kind == SubscriptionKind.Membership)
        {
            // From the first day he came without paying, or the day chosen at the desk (that choice goes to the change log).
            (start, var rule, var unpaid) = await RenewalStartAsync(memberId, currentEnd, length, chosenStart, ct);
            if (start != rule)
            {
                AuditService.Add(
                    db, now, staffId, AuditActions.RenewalStart, AuditEntities.Member, memberId.ToString(), station, null,
                    RenewalStartDetail.Write(new RenewalStartChangeDto(start.Value, rule, unpaid?.Days ?? 0)));
            }
        }

        var subscription = Subscription.Start(memberId, kind, length, price, currentEnd, today, staffId, now, planId, payment, start);
        subscription.PaymentMethodId = paymentMethodId;
        db.Subscriptions.Add(subscription);
        member.UpdatedAt = now;
        await db.SaveChangesOrConflictAsync(ct);
        await RecordPaymentAsync(subscription, cashBoxId, ct);
        await transaction.CommitAsync(ct);

        return await ProjectSubscriptions(db.Subscriptions.AsNoTracking().Where(s => s.Id == subscription.Id)).SingleAsync(ct);
    }

    /// <summary>
    /// The money of a payment into its box (A1): the one the PC names, else the receptionist's shift's, else the reception's;
    /// another method than cash into its bank box. No member name in the row: the cafeteria PCs get the shifts' movements too.
    /// </summary>
    private async Task RecordPaymentAsync(Subscription payment, int? cashBoxId, CancellationToken ct)
    {
        if (payment.PaidAmount == 0)
        {
            return;
        }

        // The person's shift, unless it is a till's (someone who also works in the cafeteria).
        var now = clock.UtcNow;
        var shift = cashBoxId is not null ? null : await db.Shifts.AsNoTracking()
            .Where(s => s.CashierId == payment.CreatedById && s.ClosedAt == null && s.OpenedAt <= now
                        && db.CashBoxes.Any(b => b.Id == s.CashBoxId && (b.SectionId == null || b.SectionId == AccountingIds.ReceptionSection)))
            .OrderByDescending(s => s.OpenedAt)
            .Select(s => s.CashBoxId)
            .FirstOrDefaultAsync(ct);
        var till = shift ?? await book.TillBoxAsync(cashBoxId, payment.CreatedById, AccountingIds.ReceptionSection, ct);
        var box = await book.BoxOfPaymentAsync(payment.PaymentMethodId, till, ct);
        var type = payment.Kind == SubscriptionKind.PrivateTraining ? CashMovementType.PrivateTraining : CashMovementType.Subscription;
        var movement = await book.AddAsync(box, type, payment.Currency, payment.PaidAmount, payment.CreatedById, rate: payment.ExchangeRate, ct: ct);
        movement.SubscriptionId = payment.Id;
        await db.SaveChangesOrConflictAsync(ct);
    }

    /// <summary>The day a renewal with this plan would start now (<paramref name="chosen"/>: the day chosen on the screen).</summary>
    public async Task<DateOnly> RenewalStartAsync(Guid memberId, int planId, DateOnly? chosen, CancellationToken ct = default)
    {
        var plan = await FindActivePlanAsync(planId, ct);
        var end = await db.Subscriptions.AsNoTracking()
            .Where(s => s.MemberId == memberId && s.Kind == SubscriptionKind.Membership)
            .MaxAsync(s => (DateOnly?)s.EndDate, ct);
        return (await RenewalStartAsync(memberId, end, plan.Days, chosen, ct)).Start;
    }

    private async Task<(DateOnly Start, DateOnly Rule, UnpaidVisits? Unpaid)> RenewalStartAsync(
        Guid memberId, DateOnly? currentEnd, int days, DateOnly? chosen, CancellationToken ct)
    {
        var today = clock.Today;
        var unpaid = await UnpaidVisitQueries.OfMemberAsync(db, clock, memberId, currentEnd, ct);
        return (
            SubscriptionRules.ResolveRenewalStartDate(chosen, currentEnd, today, unpaid?.First, days),
            SubscriptionRules.GetRenewalStartDate(currentEnd, today, unpaid?.First, days),
            unpaid);
    }

    private static IQueryable<SubscriptionDto> ProjectSubscriptions(IQueryable<Subscription> query) =>
        query.Select(s => new SubscriptionDto(
            s.Id, s.MemberId, s.Kind, s.PlanId, s.Months, s.StartDate, s.EndDate, s.PricePaid, s.CreatedById, s.CreatedBy!.FullName, s.CreatedAt,
            s.Currency, s.PaidAmount, s.ExchangeRate, s.PriceCurrency, s.PaymentMethodId, s.Days));

    private static void ApplyDetails(
        Member member, string? firstName, string? lastName, string? fatherName, string? motherName,
        DateOnly? birthDate, string? birthPlace, string? nationalNo, string? phone, string? notes)
    {
        member.FirstName = Guard.Required(firstName, "First name", Member.NameMaxLength);
        member.LastName = Guard.Required(lastName, "Surname", Member.NameMaxLength);
        member.FatherName = Guard.Optional(fatherName, "Father's name", Member.NameMaxLength);
        member.MotherName = Guard.Optional(motherName, "Mother's name", Member.NameMaxLength);
        member.BirthDate = birthDate;
        member.BirthPlace = Guard.Optional(birthPlace, "Birth place", Member.NameMaxLength);
        var national = Guard.Optional(nationalNo, "National number", Member.NationalNoMaxLength);
        member.NationalNo = national is null ? null : SearchText.NormalizeDigits(national).Replace(" ", "", StringComparison.Ordinal);
        member.Phone = Guard.Optional(PhoneNumber.Normalize(phone), "Phone", Member.PhoneMaxLength);
        member.Notes = Guard.Optional(notes, "Notes", Member.NotesMaxLength);
        member.RefreshSearchName();
    }

    private async Task EnsureNationalNoFreeAsync(string? nationalNo, Guid memberId, CancellationToken ct)
    {
        if (nationalNo is not null && await db.Members.AnyAsync(m => m.NationalNo == nationalNo && m.Id != memberId, ct))
        {
            throw DbErrors.ToConflict("ux_members_national_no");
        }
    }

    private async Task<Member> FindAsync(Guid id, CancellationToken ct) =>
        await db.Members.FindAsync([id], ct) ?? throw NotFound(id);

    private async Task<Plan> FindActivePlanAsync(int planId, CancellationToken ct)
    {
        var plan = await db.Plans.FindAsync([planId], ct);
        return plan is { IsActive: true }
            ? plan
            : throw new NotFoundException("plan_not_found", $"Plan {planId} does not exist or is not active.");
    }

    private static NotFoundException NotFound(Guid id) => new("member_not_found", $"Member {id} does not exist.");
}
