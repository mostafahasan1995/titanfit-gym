using System.Net;
using System.Text;
using Gym.Client;
using Gym.Client.Sample;

namespace Gym.IntegrationTests.Api;

/// <summary>
/// H3 documents and contracts on the real API and PostgreSQL (docs/PLAN.md "Documents and contracts (H3)"): the seeded
/// templates, a version per save and "Restore default", the placeholders filled from the gym, a member and an employee,
/// the contract from draft to signed (frozen), expiring, expired, renewed and ended, acceptances never required, and the
/// permissions.
/// </summary>
public sealed class DocumentFlowTests(ApiFactory fx) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task The_four_templates_are_seeded_once_with_their_ready_text_in_both_languages()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart);
        var admin = await fx.AdminAsync();
        var templates = await admin.GetDocumentTemplatesAsync();
        Assert.Equal(DocumentCodes.All, templates.Select(t => t.Code));
        foreach (var template in templates)
        {
            var first = (await admin.GetDocumentVersionsAsync(template.Id)).Single(v => v.Number == 1);
            Assert.True(first.IsDefault);
            var text = await admin.GetDocumentVersionAsync(first.Id);
            var builtIn = DocumentDefaults.For(template.Code)!;
            Assert.Equal(builtIn.SectionsAr, text.SectionsAr);
            Assert.Equal(builtIn.SectionsEn, text.SectionsEn);
            Assert.False(string.IsNullOrWhiteSpace(template.DescriptionEn));
        }

        await using (var db = fx.CreateDbContext())
        {
            await DocumentSeeds.SeedAsync(db, DateTime.UtcNow);
            Assert.Equal(4, await db.DocumentTemplates.CountAsync());
            Assert.Equal(4, await db.DocumentTemplateVersions.CountAsync(v => v.Number == 1));
        }

        Assert.Equal(DocumentPlaceholders.All.Count, (await admin.GetDocumentPlaceholdersAsync()).Count);
    }

    [Fact]
    public async Task Every_save_is_a_new_version_the_same_text_is_not_and_restore_default_brings_the_ready_text_back()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(1));
        var admin = await fx.AdminAsync();
        var privacy = (await admin.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var before = await admin.GetDocumentTemplateAsync(privacy.Id);
        var start = before.Version.Number;
        List<DocumentSection> sections = [.. before.SectionsAr, new DocumentSection("الكاميرات", "توجد كاميرات مراقبة في الصالة. {{gym.phone}} {{typo.key}}")];

        var saved = await admin.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(privacy.NameEn, privacy.NameAr, sections, before.SectionsEn, "Cameras"));
        Assert.Equal((start + 1, false, "Cameras", "Owner"), (saved.Version.Number, saved.Version.IsDefault, saved.Version.Note, saved.Version.CreatedBy));
        Assert.Equal(["typo.key"], saved.UnknownPlaceholders);
        Assert.Equal(start + 1, (await admin.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(privacy.NameEn, privacy.NameAr, sections, before.SectionsEn))).Version.Number);

        var versions = await admin.GetDocumentVersionsAsync(privacy.Id);
        Assert.Equal((start + 1, true, false), (versions[0].Number, versions[0].IsCurrent, versions[1].IsCurrent));
        Assert.Equal(before.SectionsAr, (await admin.GetDocumentTemplateAsync(privacy.Id, versions[1].Id)).SectionsAr);
        Assert.Equal(start + 1, (await admin.GetDocumentTemplatesAsync()).Single(t => t.Id == privacy.Id).CurrentVersion);

        var restored = await admin.RestoreDefaultDocumentTemplateAsync(privacy.Id);
        Assert.Equal((start + 2, true), (restored.Version.Number, restored.Version.IsDefault));
        Assert.Equal(DocumentDefaults.For(DocumentCodes.PrivacyPolicy)!.SectionsAr, restored.SectionsAr);
        Assert.Equal(start + 2, (await admin.RestoreDefaultDocumentTemplateAsync(privacy.Id)).Version.Number);

        var tooLong = await Assert.ThrowsAsync<GymApiException>(() => admin.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(
            privacy.NameEn, privacy.NameAr, [new DocumentSection("t", new string('x', 20_001))], [])));
        Assert.Equal((HttpStatusCode.BadRequest, "invalid_template"), (tooLong.StatusCode, tooLong.Code));
        var missing = await Assert.ThrowsAsync<GymApiException>(() => admin.GetDocumentTemplateAsync(999_999));
        Assert.Equal((HttpStatusCode.NotFound, "document_template_not_found"), (missing.StatusCode, missing.Code));
    }

    [Fact]
    public async Task Documents_are_filled_from_the_gym_details_and_the_member_and_print_in_both_languages()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(2));
        var admin = await fx.AdminAsync();
        var settings = await admin.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, "Titan Fit LLC", "Damascus, Mazzeh", "011 611 2233", "Khaled", ""));
        Assert.Equal(("Titan Fit LLC", "Damascus, Mazzeh", "Khaled", 30), (settings.LegalName, settings.Address, settings.ManagerName, settings.ContractNoticeDays));
        Assert.Null(settings.RegistrationNo);
        Assert.Equal("Titan Fit LLC", (await (await fx.ReceptionAsync()).GetDocumentSettingsAsync()).LegalName);
        var invalid = await Assert.ThrowsAsync<GymApiException>(() => admin.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, ContractNoticeDays: 400)));
        Assert.Equal("invalid_setting", invalid.Code);

        var member = await admin.NewMemberAsync(firstName: "Rami", lastName: "Saleh");
        var terms = (await admin.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.MemberTerms);
        var en = await admin.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(DocumentLanguage.En, MemberId: member.Id, Logo: false));
        Assert.Equal(("Titan Fit LLC", false, false, "Membership terms and conditions"), (en.Header.LegalName, en.RightToLeft, en.Header.ShowLogo, en.Title));
        var acceptance = en.Sections[^1].Blocks.Single().Text;
        Assert.Contains(member.FullName, acceptance, StringComparison.Ordinal);
        Assert.Contains(MemberNumber.Format(member.MemberNo), acceptance, StringComparison.Ordinal);
        Assert.Contains(DocumentPlaceholders.Date(fx.Today), acceptance, StringComparison.Ordinal);
        Assert.Equal(("member", member.FullName), (Assert.Single(en.Signatures).Role, en.Signatures[0].Name));

        var ar = await admin.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(MemberId: member.Id));
        Assert.True(ar.RightToLeft);
        Assert.Equal("صفحة {page} من {pages}", ar.Footer.PageLabel);
        var html = Encoding.UTF8.GetString(await admin.ExportDocumentAsync(terms.Id, DocumentExportFormat.Html, new DocumentPrintOptions(MemberId: member.Id)));
        Assert.Contains("dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains(member.FullName, html, StringComparison.Ordinal);
        var text = await admin.ExportDocumentAsync(terms.Id, DocumentExportFormat.Text, new DocumentPrintOptions(DocumentLanguage.En));
        Assert.Contains("1. Membership", Encoding.UTF8.GetString(text), StringComparison.Ordinal);

        // No subject: the placeholders print as lines to fill in on paper.
        var blank = await admin.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(DocumentLanguage.En));
        Assert.Contains(DocumentText.Blank, blank.Sections[^1].Blocks.Single().Text, StringComparison.Ordinal);
        Assert.Null(Assert.Single(blank.Signatures).Name);
    }

    [Fact]
    public async Task A_contract_is_filled_from_the_employee_frozen_when_signed_then_expiring_expired_renewed_and_ended()
    {
        fx.Time.SetToday(new DateOnly(2027, 1, 10));
        var admin = await fx.AdminAsync();
        var head = (await admin.GetPositionsAsync()).Single(p => p.Code == PositionCodes.HeadTrainer);
        await admin.SetPositionTermsAsync(head.Id, new SetPositionTermsRequest(new DateOnly(2027, 1, 1), 350m, 143, 1.5m, 14));
        var shift = (await admin.GetWorkShiftsAsync()).First(s => s.Group == ShiftGroup.Trainers);
        var staff = await admin.CreateStaffAsync(new CreateStaffRequest("Fadi Khoury", StaffType.ClubTrainer, Phone: "0944111222", PositionId: head.Id));
        await admin.UpdateEmploymentAsync(staff.Id, new UpdateEmploymentRequest(head.Id, shift.Id, DayOfWeek.Friday, NationalNo: TestData.NationalNo()));
        await admin.SetStaffPayAsync(staff.Id, new SaveStaffPayRequest(MonthlyAllowance: 20m, ExtraLeaveDays: 2));

        var draft = await admin.CreateStaffContractAsync(new CreateStaffContractRequest(staff.Id, new DateOnly(2027, 2, 1), 12, 3));
        var c = draft.Contract;
        Assert.Equal((ContractStatus.Draft, new DateOnly(2028, 1, 31), new DateOnly(2027, 4, 30), "Head trainer", "C-" + c.Id.ToString("D5", System.Globalization.CultureInfo.InvariantCulture)),
            (c.Status, c.EndDate, c.ProbationEnd!.Value, c.PositionNameEn, c.Number));
        Assert.Equal(("350", "دولار أمريكي", "20 دولار أمريكي", "16", "الجمعة", "143"),
            (draft.Values["salary"], draft.Values["currency"], draft.Values["allowance"], draft.Values["leave_days"], draft.Values["day_off"], draft.Values["monthly_hours"]));
        Assert.Contains(draft.RenderedAr, s => s.Body.Contains("Fadi Khoury", StringComparison.Ordinal));
        Assert.DoesNotContain(draft.RenderedAr.Concat(draft.RenderedEn), s => s.Body.Contains("{{", StringComparison.Ordinal));

        // The manager's own value and an extra clause; the dates are not values to set by hand.
        var edited = await admin.UpdateStaffContractAsync(c.Id, new UpdateStaffContractRequest(
            c.StartDate, 12, 3, DocumentLanguage.Ar, ExtraClausesAr: [new DocumentSection("بند إضافي", "يحصل الموظف على اشتراك مجاني لأحد أفراد عائلته.")],
            Overrides: new Dictionary<string, string> { ["salary"] = "375" }));
        Assert.Equal(("375", edited.SectionsAr.Count + 1), (edited.Values["salary"], edited.RenderedAr.Count));
        var wrongKey = await Assert.ThrowsAsync<GymApiException>(() => admin.UpdateStaffContractAsync(c.Id, new UpdateStaffContractRequest(
            c.StartDate, 12, 3, Overrides: new Dictionary<string, string> { ["contract.start"] = "01/01/2000" })));
        Assert.Equal("invalid_placeholder", wrongKey.Code);
        var draftPrint = await admin.PrintStaffContractAsync(c.Id, DocumentLanguage.En);
        Assert.Equal("DRAFT", draftPrint.Watermark);
        Assert.Contains(draftPrint.Sections.SelectMany(s => s.Blocks), b => b.Text.Contains("375 US dollars", StringComparison.Ordinal));

        // Signed on the screen: the text and the data are frozen.
        var png = SampleSignature.Png();
        var notPng = await Assert.ThrowsAsync<GymApiException>(() => admin.SignStaffContractAsync(c.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, EmployeeSignature: [1, 2, 3])));
        Assert.Equal("invalid_signature", notPng.Code);
        var large = new byte[ContractRules.MaxSignatureBytes + 10];
        png.CopyTo(large, 0);
        var tooLarge = await Assert.ThrowsAsync<GymApiException>(() => admin.SignStaffContractAsync(c.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, ManagerSignature: large)));
        Assert.Equal("signature_too_large", tooLarge.Code);
        var none = await Assert.ThrowsAsync<GymApiException>(() => admin.SignStaffContractAsync(c.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen)));
        Assert.Equal("signature_required", none.Code);

        var signed = await admin.SignStaffContractAsync(c.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, new DateOnly(2027, 1, 12), png, png));
        Assert.Equal((ContractStatus.Signed, new DateOnly(2027, 1, 12), "Owner", true), (signed.Contract.Status, signed.Contract.SignedOn!.Value, signed.Contract.SignedBy, signed.Contract.HasManagerSignature));
        Assert.Equal(png, await admin.GetContractSignatureAsync(c.Id, ContractSigner.Employee));
        var frozen = signed.RenderedAr;

        var template = (await admin.GetDocumentTemplatesAsync()).Single(t => t.IsContract);
        var templateText = await admin.GetDocumentTemplateAsync(template.Id);
        await admin.SaveDocumentTemplateAsync(template.Id, new SaveDocumentTemplateRequest(template.NameEn, template.NameAr, [new DocumentSection("نص جديد", "{{staff.name}} فقط")], templateText.SectionsEn));
        await admin.SetPositionTermsAsync(head.Id, new SetPositionTermsRequest(new DateOnly(2027, 2, 1), 500m, 143, 1.5m, 20));
        var after = await admin.GetStaffContractAsync(c.Id);
        Assert.Equal(frozen, after.RenderedAr);
        Assert.Equal(("375", "16"), (after.Values["salary"], after.Values["leave_days"]));
        var print = await admin.PrintStaffContractAsync(c.Id);
        Assert.Null(print.Watermark);
        Assert.Equal(frozen.Select(s => s.Title), print.Sections.Select(s => s.Title));
        Assert.All(print.Signatures, s => Assert.Equal(png, s.Image));
        foreach (var call in new Func<Task>[]
                 {
                     () => admin.UpdateStaffContractAsync(c.Id, new UpdateStaffContractRequest(c.StartDate, 6, 0)),
                     () => admin.SignStaffContractAsync(c.Id, new SignStaffContractRequest(ContractSignMethod.Paper)),
                     () => admin.ReloadStaffContractTextAsync(c.Id),
                     () => admin.DeleteStaffContractAsync(c.Id),
                 })
        {
            var locked = await Assert.ThrowsAsync<GymApiException>(call);
            Assert.Equal((HttpStatusCode.Conflict, "contract_signed"), (locked.StatusCode, locked.Code));
        }

        // Its state follows the days: active, expiring in its last 30 days (a reminder), expired.
        fx.Time.SetToday(new DateOnly(2027, 6, 1));
        Assert.Equal((ContractStatus.Active, 244), (await StatusAsync(admin, c.Id), (await admin.GetStaffContractAsync(c.Id)).Contract.DaysLeft!.Value));
        Assert.DoesNotContain(await admin.GetContractRemindersAsync(), r => r.ContractId == c.Id);
        fx.Time.SetToday(new DateOnly(2028, 1, 1));
        Assert.Equal(ContractStatus.Expiring, await StatusAsync(admin, c.Id));
        Assert.Contains(await admin.GetContractRemindersAsync(), r => r.ContractId == c.Id && r.DaysLeft == 30 && r.Status == ContractStatus.Expiring);
        fx.Time.SetToday(new DateOnly(2028, 2, 5));
        Assert.Equal(ContractStatus.Expired, await StatusAsync(admin, c.Id));
        Assert.Contains(await admin.GetContractRemindersAsync(), r => r.ContractId == c.Id && r.Status == ContractStatus.Expired);

        // Renewed: a new draft linked to it, from the template's current text, with its extra clause and own values.
        var renewal = await admin.RenewStaffContractAsync(c.Id, new RenewStaffContractRequest(Months: 6));
        Assert.Equal((c.Id, new DateOnly(2028, 2, 1), new DateOnly(2028, 7, 31), ContractStatus.Draft),
            (renewal.Contract.PreviousContractId!.Value, renewal.Contract.StartDate, renewal.Contract.EndDate, renewal.Contract.Status));
        Assert.Equal(["نص جديد"], renewal.SectionsAr.Select(s => s.Title));
        Assert.Equal((1, "375"), (renewal.ExtraClausesAr.Count, renewal.Overrides["salary"]));
        var old = (await admin.GetStaffContractAsync(c.Id)).Contract;
        Assert.Equal((ContractStatus.Expired, renewal.Contract.Id, ContractStatus.Draft), (old.Status, old.RenewalId!.Value, old.RenewalStatus!.Value));
        await admin.SignStaffContractAsync(renewal.Contract.Id, new SignStaffContractRequest(ContractSignMethod.Paper, new DateOnly(2028, 2, 5)));
        Assert.Equal([ContractStatus.Active, ContractStatus.Renewed], (await admin.GetStaffContractsAsync(staff.Id)).Select(x => x.Status));
        Assert.DoesNotContain(await admin.GetContractRemindersAsync(), r => r.StaffId == staff.Id);
        Assert.Single(await admin.GetStaffContractsAsync(status: ContractStatus.Renewed), x => x.Id == c.Id);

        // Ended early; a draft is deleted instead.
        var ended = await admin.TerminateStaffContractAsync(renewal.Contract.Id, new TerminateStaffContractRequest(new DateOnly(2028, 3, 31), "Moved away"));
        Assert.Equal((ContractStatus.Terminated, new DateOnly(2028, 3, 31), "Moved away"), (ended.Contract.Status, ended.Contract.TerminatedOn!.Value, ended.Contract.TerminationNote));
        var spare = await admin.CreateStaffContractAsync(new CreateStaffContractRequest(staff.Id, new DateOnly(2028, 4, 1), 12));
        var notSigned = await Assert.ThrowsAsync<GymApiException>(() => admin.TerminateStaffContractAsync(spare.Contract.Id, new TerminateStaffContractRequest(new DateOnly(2028, 4, 1))));
        Assert.Equal((HttpStatusCode.Conflict, "contract_not_signed"), (notSigned.StatusCode, notSigned.Code));
        await admin.DeleteStaffContractAsync(spare.Contract.Id);
        var gone = await Assert.ThrowsAsync<GymApiException>(() => admin.GetStaffContractAsync(spare.Contract.Id));
        Assert.Equal((HttpStatusCode.NotFound, "contract_not_found"), (gone.StatusCode, gone.Code));

        // The archive files keep the frozen text and the signatures.
        var html = Encoding.UTF8.GetString(await admin.ExportStaffContractAsync(c.Id, DocumentExportFormat.Html));
        Assert.Contains(c.Number, html, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", html, StringComparison.Ordinal);
        Assert.Contains("Fadi Khoury", Encoding.UTF8.GetString(await admin.ExportStaffContractAsync(c.Id, DocumentExportFormat.Text, DocumentLanguage.En)), StringComparison.Ordinal);

        // Back to the ready text for the other tests of this class.
        await admin.RestoreDefaultDocumentTemplateAsync(template.Id);
    }

    [Fact]
    public async Task Acceptances_are_recorded_with_their_version_never_required_and_a_new_version_asks_again()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(3));
        var admin = await fx.AdminAsync();
        var (reception, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        var member = await reception.NewMemberAsync();
        var templates = await reception.GetDocumentTemplatesAsync();
        var terms = templates.Single(t => t.Code == DocumentCodes.MemberTerms);
        var png = SampleSignature.Png();

        var accepted = await reception.RecordAcceptanceAsync(new AcceptDocumentRequest(
            terms.Id, MemberId: member.Id, Context: AcceptanceContext.Registration, Signature: png, Station: "Reception 1"));
        Assert.Equal((terms.CurrentVersionId, true, true, "Reception 1", receptionist.FullName, member.FullName),
            (accepted.VersionId, accepted.IsCurrentVersion, accepted.HasSignature, accepted.Station, accepted.RecordedBy, accepted.MemberName));
        Assert.Equal(png, await admin.GetAcceptanceSignatureAsync(accepted.Id));
        var status = await reception.GetAcceptanceStatusAsync(memberId: member.Id);
        Assert.Equal([DocumentCodes.PrivacyPolicy, DocumentCodes.MemberTerms], status.Select(s => s.Code));
        Assert.True(status.Single(s => s.Code == DocumentCodes.MemberTerms).AcceptedCurrent);
        Assert.Null(status.Single(s => s.Code == DocumentCodes.PrivacyPolicy).Latest);

        // The manager edits the terms: the member's acceptance is of an older version now; he still renews (never required).
        var text = await admin.GetDocumentTemplateAsync(terms.Id);
        await admin.SaveDocumentTemplateAsync(terms.Id, new SaveDocumentTemplateRequest(
            terms.NameEn, terms.NameAr, [.. text.SectionsAr, new DocumentSection("بند جديد", "نص")], text.SectionsEn));
        Assert.False((await reception.GetAcceptanceStatusAsync(memberId: member.Id)).Single(s => s.Code == DocumentCodes.MemberTerms).AcceptedCurrent);
        Assert.False(Assert.Single(await reception.GetAcceptancesAsync(memberId: member.Id)).IsCurrentVersion);
        await reception.RenewMemberAsync(member.Id, await reception.PlanIdAsync(1));

        // The acceptance prints with the version he accepted and his signature.
        var print = await reception.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(AcceptanceId: accepted.Id));
        Assert.Equal(png, Assert.Single(print.Signatures).Image);
        Assert.DoesNotContain(print.Sections, s => s.Title == "بند جديد");
        Assert.Equal(text.SectionsAr.Count, print.Sections.Count);

        // A staff member acknowledges the company policy (Admin app, online).
        var policy = templates.Single(t => t.Code == DocumentCodes.CompanyPolicy);
        var acknowledged = await admin.RecordAcceptanceAsync(new AcceptDocumentRequest(policy.Id, StaffId: receptionist.Id, Language: DocumentLanguage.En));
        Assert.Equal((receptionist.FullName, "Owner", DocumentLanguage.En), (acknowledged.StaffName, acknowledged.RecordedBy, acknowledged.Language));
        var staffStatus = await admin.GetAcceptanceStatusAsync(staffId: receptionist.Id);
        Assert.Equal([DocumentCodes.PrivacyPolicy, DocumentCodes.CompanyPolicy], staffStatus.Select(s => s.Code));
        Assert.True(staffStatus.Single(s => s.Code == DocumentCodes.CompanyPolicy).AcceptedCurrent);

        // The same id again changes nothing; wrong requests are refused.
        var again = await reception.RecordAcceptanceAsync(new AcceptDocumentRequest(terms.Id, MemberId: member.Id, Id: accepted.Id));
        Assert.Equal(accepted.AcceptedAt, again.AcceptedAt);
        Assert.Single(await reception.GetAcceptancesAsync(memberId: member.Id));
        var neither = await Assert.ThrowsAsync<GymApiException>(() => reception.RecordAcceptanceAsync(new AcceptDocumentRequest(terms.Id)));
        Assert.Equal("validation", neither.Code);
        var otherVersion = await Assert.ThrowsAsync<GymApiException>(() => reception.RecordAcceptanceAsync(new AcceptDocumentRequest(terms.Id, MemberId: member.Id, VersionId: policy.CurrentVersionId)));
        Assert.Equal("invalid_version", otherVersion.Code);
        var jpeg = await Assert.ThrowsAsync<GymApiException>(() => reception.RecordAcceptanceAsync(new AcceptDocumentRequest(terms.Id, MemberId: member.Id, Signature: TestData.TinyJpeg)));
        Assert.Equal("invalid_signature", jpeg.Code);
        await admin.RestoreDefaultDocumentTemplateAsync(terms.Id);
    }

    [Fact]
    public async Task Templates_are_read_by_any_login_edited_with_documents_and_contracts_need_their_own_permission()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(4));
        var admin = await fx.AdminAsync();
        var reception = await fx.ReceptionAsync();
        var cashier = await fx.CashierAsync();
        var templates = await reception.GetDocumentTemplatesAsync();
        var privacy = templates.Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var contract = templates.Single(t => t.IsContract);
        var privacyText = await cashier.GetDocumentTemplateAsync(privacy.Id);
        await reception.GetDocumentPlaceholdersAsync();
        await cashier.GetDocumentSettingsAsync();
        await reception.PrintDocumentAsync(privacy.Id);
        var same = new SaveDocumentTemplateRequest(privacy.NameEn, privacy.NameAr, privacyText.SectionsAr, privacyText.SectionsEn);

        await AssertForbiddenAsync(() => reception.SaveDocumentTemplateAsync(privacy.Id, same));
        await AssertForbiddenAsync(() => reception.RestoreDefaultDocumentTemplateAsync(privacy.Id));
        await AssertForbiddenAsync(() => reception.GetDocumentVersionsAsync(privacy.Id));
        await AssertForbiddenAsync(() => reception.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, "X")));
        await AssertForbiddenAsync(() => reception.GetStaffContractsAsync());
        await AssertForbiddenAsync(() => reception.GetContractRemindersAsync());
        var adminId = (await admin.GetMeAsync()).Id;
        await AssertForbiddenAsync(() => reception.PrintDocumentAsync(contract.Id, new DocumentPrintOptions(StaffId: adminId)));
        await AssertForbiddenAsync(() => cashier.PrintDocumentAsync(privacy.Id));
        await AssertForbiddenAsync(() => cashier.GetAcceptancesAsync());

        // A position given "documents" edits the templates at once; a staff member's pay prints only with the pay or contracts permission.
        var supervisor = (await admin.GetPositionPermissionsAsync()).Single(p => p.Code == PositionCodes.Supervisor);
        await admin.SetPositionTermsAsync(supervisor.PositionId, new SetPositionTermsRequest(new DateOnly(fx.Today.Year, fx.Today.Month, 1), 300m, 208));
        var username = "sup" + Guid.NewGuid().ToString("N")[..6];
        var person = await admin.CreateStaffAsync(new CreateStaffRequest(
            "Supervisor " + username, StaffType.Other, Username: username, Password: ApiFactory.StaffPassword, PositionId: supervisor.PositionId));
        var client = fx.Anonymous();
        await client.LoginAsync(username, ApiFactory.StaffPassword);
        try
        {
            await admin.SetPositionPermissionsAsync(supervisor.PositionId, new SetPositionPermissionsRequest([PermissionNames.AppAdmin, PermissionNames.Documents]));
            Assert.Equal(privacy.CurrentVersion, (await client.SaveDocumentTemplateAsync(privacy.Id, same)).Version.Number);
            await client.GetDocumentVersionsAsync(privacy.Id);
            await AssertForbiddenAsync(() => client.GetStaffContractsAsync());
            var noPay = await client.PrintDocumentAsync(contract.Id, new DocumentPrintOptions(StaffId: person.Id));
            Assert.Contains(noPay.Sections.SelectMany(s => s.Blocks), b => b.Text.StartsWith("الراتب الشهري: " + DocumentText.Blank, StringComparison.Ordinal));
            var withPay = await admin.PrintDocumentAsync(contract.Id, new DocumentPrintOptions(StaffId: person.Id));
            Assert.Contains(withPay.Sections.SelectMany(s => s.Blocks), b => b.Text.StartsWith("الراتب الشهري: 300 دولار أمريكي", StringComparison.Ordinal));

            await admin.SetPositionPermissionsAsync(supervisor.PositionId, new SetPositionPermissionsRequest([PermissionNames.AppAdmin, PermissionNames.DocumentsContracts]));
            var made = await client.CreateStaffContractAsync(new CreateStaffContractRequest(person.Id, fx.Today, 12));
            Assert.Equal("300", made.Values["salary"]);
            await client.GetContractRemindersAsync();
            await AssertForbiddenAsync(() => client.SaveDocumentTemplateAsync(privacy.Id, same));
            await client.DeleteStaffContractAsync(made.Contract.Id);
        }
        finally
        {
            await admin.SetPositionPermissionsAsync(supervisor.PositionId, new SetPositionPermissionsRequest([]));
        }
    }

    private static async Task<ContractStatus> StatusAsync(GymApiClient client, int id) => (await client.GetStaffContractAsync(id)).Contract.Status;

    private static async Task AssertForbiddenAsync(Func<Task> call)
    {
        var refused = await Assert.ThrowsAsync<GymApiException>(call);
        Assert.Equal((HttpStatusCode.Forbidden, "not_allowed"), (refused.StatusCode, refused.Code));
    }
}
