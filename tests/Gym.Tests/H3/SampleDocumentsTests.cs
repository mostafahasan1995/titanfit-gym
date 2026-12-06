using System.Net;
using System.Text;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.H3;

/// <summary>
/// H3 in the sample (docs/PLAN.md "Documents and contracts (H3)"): the data the Admin and Reception screens will be built
/// on (templates with a history, contracts in every state, acceptances), following the server's rules: a version per save,
/// "Restore default", a signed contract frozen, the renewal chain, the reminders, acceptances never required.
/// </summary>
public sealed class SampleDocumentsTests
{
    private readonly SampleGymApi api = new();

    [Fact]
    public async Task The_four_templates_have_a_history_with_an_edit_and_a_restored_default()
    {
        var templates = await api.GetDocumentTemplatesAsync();
        Assert.Equal(DocumentCodes.All, templates.Select(t => t.Code));
        Assert.All(templates, t => Assert.False(string.IsNullOrWhiteSpace(t.DescriptionAr)));

        var policy = templates.Single(t => t.Code == DocumentCodes.CompanyPolicy);
        Assert.Equal((2, false), (policy.CurrentVersion, policy.IsDefault));
        var terms = templates.Single(t => t.Code == DocumentCodes.MemberTerms);
        Assert.Equal((3, true), (terms.CurrentVersion, terms.IsDefault));
        var history = await api.GetDocumentVersionsAsync(terms.Id);
        Assert.Equal([3, 2, 1], history.Select(v => v.Number));
        Assert.Equal([true, false, false], history.Select(v => v.IsCurrent));
        var edited = await api.GetDocumentVersionAsync(history[1].Id);
        Assert.Contains(edited.SectionsAr, s => s.Body.Contains("خلال 3 أيام", StringComparison.Ordinal));
        Assert.DoesNotContain((await api.GetDocumentTemplateAsync(terms.Id)).SectionsAr, s => s.Body.Contains("خلال 3 أيام", StringComparison.Ordinal));

        var contract = await api.GetDocumentTemplateAsync(templates.Single(t => t.IsContract).Id);
        Assert.Empty(contract.UnknownPlaceholders);
        Assert.Equal(DocumentDefaults.LegalNoteAr, contract.LegalNoteAr);
        Assert.Equal(DocumentPlaceholders.All.Count, (await api.GetDocumentPlaceholdersAsync()).Count);
    }

    [Fact]
    public async Task Saving_makes_a_new_version_the_same_text_does_not_and_restore_default_brings_the_ready_text_back()
    {
        var privacy = (await api.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var detail = await api.GetDocumentTemplateAsync(privacy.Id);
        var changed = detail.SectionsAr.Append(new DocumentSection("كاميرات المراقبة", "- توجد كاميرات في الصالة.\nهاتف: {{gym.phone}} {{oops}}")).ToList();

        var saved = await api.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(privacy.NameEn, privacy.NameAr, changed, detail.SectionsEn, "Cameras"));
        Assert.Equal((2, false, "Cameras"), (saved.Version.Number, saved.Version.IsDefault, saved.Version.Note));
        Assert.Equal(["oops"], saved.UnknownPlaceholders);
        var again = await api.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(privacy.NameEn, privacy.NameAr, changed, detail.SectionsEn));
        Assert.Equal(2, again.Version.Number);

        var restored = await api.RestoreDefaultDocumentTemplateAsync(privacy.Id);
        Assert.Equal((3, true), (restored.Version.Number, restored.Version.IsDefault));
        Assert.Equal(DocumentDefaults.For(DocumentCodes.PrivacyPolicy)!.SectionsAr, restored.SectionsAr);

        var tooMany = await Assert.ThrowsAsync<GymApiException>(() => api.SaveDocumentTemplateAsync(privacy.Id, new SaveDocumentTemplateRequest(
            privacy.NameEn, privacy.NameAr, Enumerable.Range(0, 101).Select(i => new DocumentSection("t", "b")).ToList(), [])));
        Assert.Equal("invalid_template", tooMany.Code);
    }

    [Fact]
    public async Task There_are_contracts_in_every_state_and_the_reminders_list_the_expiring_and_the_expired()
    {
        var contracts = await api.GetStaffContractsAsync();
        foreach (var status in Enum.GetValues<ContractStatus>())
        {
            Assert.Contains(contracts, c => c.Status == status);
        }

        var expiring = contracts.Single(c => c.Status == ContractStatus.Expiring);
        Assert.InRange(expiring.DaysLeft!.Value, 0, 30);
        Assert.Equal(ContractStatus.Draft, expiring.RenewalStatus);
        var renewed = contracts.Single(c => c.Status == ContractStatus.Renewed);
        var renewal = contracts.Single(c => c.Id == renewed.RenewalId);
        Assert.Equal((renewed.Id, ContractStatus.Active, renewed.EndDate.AddDays(1)), (renewal.PreviousContractId!.Value, renewal.Status, renewal.StartDate));
        Assert.Contains(contracts, c => c.SignMethod == ContractSignMethod.OnScreen && c.HasEmployeeSignature && c.HasManagerSignature);
        Assert.Contains(contracts, c => c.SignMethod == ContractSignMethod.Paper && !c.HasEmployeeSignature);
        Assert.NotNull(contracts.Single(c => c.Status == ContractStatus.Terminated).TerminationNote);

        var reminders = await api.GetContractRemindersAsync();
        Assert.Equal([ContractStatus.Expiring, ContractStatus.Expired], reminders.Select(r => r.Status).Order());
        Assert.Equal(expiring.RenewalId, reminders.Single(r => r.Status == ContractStatus.Expiring).RenewalId);

        var signed = contracts.First(c => c.HasEmployeeSignature);
        var png = await api.GetContractSignatureAsync(signed.Id, ContractSigner.Employee);
        Assert.True(ContractRules.IsPng(png));
        Assert.Null(await api.GetContractSignatureAsync(contracts.First(c => c.SignMethod == ContractSignMethod.Paper).Id, ContractSigner.Manager));
    }

    [Fact]
    public async Task A_draft_is_filled_from_the_employee_and_his_position_and_changes_until_it_is_signed()
    {
        var draft = (await api.GetStaffContractsAsync(status: ContractStatus.Draft)).Single(c => c.PreviousContractId is null);
        var detail = await api.GetStaffContractAsync(draft.Id);
        Assert.Equal("15 دولار أمريكي", detail.Values["allowance"]);
        Assert.Equal(draft.StaffName, detail.Values["staff.name"]);
        Assert.False(string.IsNullOrWhiteSpace(detail.Values["position.name"]));
        Assert.Single(detail.ExtraClausesAr);
        Assert.Equal(detail.SectionsAr.Count + 1, detail.RenderedAr.Count);
        Assert.DoesNotContain(detail.RenderedAr, s => s.Body.Contains("{{", StringComparison.Ordinal));
        Assert.Contains(detail.RenderedAr, s => s.Body.Contains(draft.StaffName, StringComparison.Ordinal));

        var moved = await api.UpdateStaffContractAsync(draft.Id, new UpdateStaffContractRequest(
            draft.StartDate.AddDays(3), 12, 3, DocumentLanguage.Ar, Overrides: new Dictionary<string, string> { ["salary"] = "275" }));
        Assert.Equal((ContractRules.EndDate(draft.StartDate.AddDays(3), 12), "275", "3 أشهر"), (moved.Contract.EndDate, moved.Values["salary"], moved.Values["probation.duration"]));
        var wrongKey = await Assert.ThrowsAsync<GymApiException>(() => api.UpdateStaffContractAsync(draft.Id, new UpdateStaffContractRequest(
            draft.StartDate, 12, 0, Overrides: new Dictionary<string, string> { ["contract.end"] = "never" })));
        Assert.Equal("invalid_placeholder", wrongKey.Code);

        var noSignature = await Assert.ThrowsAsync<GymApiException>(() => api.SignStaffContractAsync(draft.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen)));
        Assert.Equal("signature_required", noSignature.Code);
        var notPng = await Assert.ThrowsAsync<GymApiException>(() => api.SignStaffContractAsync(draft.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, EmployeeSignature: [1, 2, 3])));
        Assert.Equal("invalid_signature", notPng.Code);

        var signed = await api.SignStaffContractAsync(draft.Id, new SignStaffContractRequest(ContractSignMethod.OnScreen, api.Today, SampleSignature.Png(), SampleSignature.Png()));
        Assert.Equal((ContractStatus.Signed, api.Today), (signed.Contract.Status, signed.Contract.SignedOn!.Value));
        var frozen = signed.RenderedAr;

        // The template changes later: the signed contract does not.
        var template = (await api.GetDocumentTemplatesAsync()).Single(t => t.IsContract);
        var text = await api.GetDocumentTemplateAsync(template.Id);
        await api.SaveDocumentTemplateAsync(template.Id, new SaveDocumentTemplateRequest(
            template.NameEn, template.NameAr, [new DocumentSection("بند جديد", "نص مختلف تمامًا")], text.SectionsEn));
        Assert.Equal(frozen, (await api.GetStaffContractAsync(draft.Id)).RenderedAr);
        var print = await api.PrintStaffContractAsync(draft.Id);
        Assert.Null(print.Watermark);
        Assert.Equal(frozen.Select(s => s.Title), print.Sections.Select(s => s.Title));
        Assert.All(print.Signatures, s => Assert.True(ContractRules.IsPng(s.Image)));

        var locked = await Assert.ThrowsAsync<GymApiException>(() => api.UpdateStaffContractAsync(draft.Id, new UpdateStaffContractRequest(draft.StartDate, 12, 0)));
        Assert.Equal((HttpStatusCode.Conflict, "contract_signed"), (locked.StatusCode, locked.Code));
        var noDelete = await Assert.ThrowsAsync<GymApiException>(() => api.DeleteStaffContractAsync(draft.Id));
        Assert.Equal("contract_signed", noDelete.Code);
    }

    [Fact]
    public async Task A_renewal_is_a_new_draft_linked_to_the_contract_and_signing_it_marks_the_old_one_renewed()
    {
        var expired = (await api.GetStaffContractsAsync(status: ContractStatus.Expired)).Single();
        var renewal = await api.RenewStaffContractAsync(expired.Id, new RenewStaffContractRequest());
        Assert.Equal((expired.Id, expired.EndDate.AddDays(1), expired.Months, ContractStatus.Draft), (renewal.Contract.PreviousContractId!.Value, renewal.Contract.StartDate, renewal.Contract.Months, renewal.Contract.Status));
        Assert.Equal(ContractStatus.Expired, (await api.GetStaffContractAsync(expired.Id)).Contract.Status);
        Assert.Equal(renewal.Contract.Id, (await api.GetStaffContractAsync(expired.Id)).Contract.RenewalId);

        await api.SignStaffContractAsync(renewal.Contract.Id, new SignStaffContractRequest(ContractSignMethod.Paper));
        Assert.Equal(ContractStatus.Renewed, (await api.GetStaffContractAsync(expired.Id)).Contract.Status);
        Assert.DoesNotContain(await api.GetContractRemindersAsync(), r => r.ContractId == expired.Id);

        var ended = await api.TerminateStaffContractAsync(renewal.Contract.Id, new TerminateStaffContractRequest(api.Today.AddDays(5), "انتقل إلى فرع آخر"));
        Assert.Equal((ContractStatus.Terminated, (int?)null), (ended.Contract.Status, ended.Contract.DaysLeft));

        var draft = await api.CreateStaffContractAsync(new CreateStaffContractRequest(expired.StaffId, api.Today, 6));
        var notSigned = await Assert.ThrowsAsync<GymApiException>(() => api.TerminateStaffContractAsync(draft.Contract.Id, new TerminateStaffContractRequest(api.Today)));
        Assert.Equal("contract_not_signed", notSigned.Code);
        await api.DeleteStaffContractAsync(draft.Contract.Id);
        Assert.DoesNotContain(await api.GetStaffContractsAsync(expired.StaffId), c => c.Id == draft.Contract.Id);
    }

    [Fact]
    public async Task Acceptances_are_recorded_never_required_and_tell_who_accepted_an_older_version()
    {
        var terms = (await api.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.MemberTerms);
        var accepted = await api.GetAcceptancesAsync(templateId: terms.Id);
        Assert.Contains(accepted, a => a.IsCurrentVersion && a.HasSignature);
        var older = accepted.First(a => !a.IsCurrentVersion);
        var status = await api.GetAcceptanceStatusAsync(memberId: older.MemberId);
        var termsStatus = status.Single(s => s.Code == DocumentCodes.MemberTerms);
        Assert.False(termsStatus.AcceptedCurrent);
        Assert.Equal(2, termsStatus.Latest!.Version);
        Assert.DoesNotContain(status, s => s.Code is DocumentCodes.CompanyPolicy or DocumentCodes.EmploymentContract);

        // The member accepts again at the renewal, with a signature.
        var again = await api.RecordAcceptanceAsync(new AcceptDocumentRequest(
            terms.Id, MemberId: older.MemberId, Context: AcceptanceContext.Renewal, Signature: SampleSignature.Png(), Station: "Reception 2"));
        Assert.True(again.IsCurrentVersion);
        Assert.True((await api.GetAcceptanceStatusAsync(memberId: older.MemberId)).Single(s => s.Code == DocumentCodes.MemberTerms).AcceptedCurrent);
        Assert.True(ContractRules.IsPng(await api.GetAcceptanceSignatureAsync(again.Id)));

        var staffStatus = await api.GetAcceptanceStatusAsync(staffId: (await api.GetAcceptancesAsync()).First(a => a.StaffId is not null).StaffId);
        Assert.Equal([DocumentCodes.PrivacyPolicy, DocumentCodes.CompanyPolicy], staffStatus.Select(s => s.Code));

        var both = await Assert.ThrowsAsync<GymApiException>(() => api.RecordAcceptanceAsync(new AcceptDocumentRequest(terms.Id)));
        Assert.Equal("validation", both.Code);

        // The acceptance prints with the version, the member and his signature.
        var print = await api.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(AcceptanceId: again.Id));
        var box = Assert.Single(print.Signatures);
        Assert.Equal((again.MemberName, true), (box.Name, ContractRules.IsPng(box.Image)));
        Assert.Contains(print.Sections, s => s.Blocks.Any(b => b.Text.Contains(again.MemberName!, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Documents_print_in_both_languages_with_the_gyms_details_and_export_for_the_archive()
    {
        await api.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, Address: "", ManagerName: "مدير جديد", ContractNoticeDays: 45));
        var settings = await api.GetDocumentSettingsAsync();
        Assert.Null(settings.Address);
        Assert.Equal(("مدير جديد", 45, "نادي تايتن فت الرياضي"), (settings.ManagerName, settings.ContractNoticeDays, settings.LegalName));
        var bad = await Assert.ThrowsAsync<GymApiException>(() => api.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, ContractNoticeDays: 400)));
        Assert.Equal("invalid_setting", bad.Code);

        var privacy = (await api.GetDocumentTemplatesAsync()).Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var ar = await api.PrintDocumentAsync(privacy.Id);
        Assert.True(ar.RightToLeft);
        Assert.Equal("نادي تايتن فت الرياضي", ar.Header.LegalName);
        Assert.Contains(ar.Sections.SelectMany(s => s.Blocks), b => b.Text.Contains(DocumentText.Blank, StringComparison.Ordinal)); // no address now
        var en = await api.PrintDocumentAsync(privacy.Id, new DocumentPrintOptions(DocumentLanguage.En, Logo: false));
        Assert.Equal((false, false, "Privacy policy"), (en.RightToLeft, en.Header.ShowLogo, en.Title));

        var contract = (await api.GetStaffContractsAsync(status: ContractStatus.Active)).First();
        var html = Encoding.UTF8.GetString(await api.ExportStaffContractAsync(contract.Id, DocumentExportFormat.Html));
        Assert.Contains(contract.StaffName, html, StringComparison.Ordinal);
        Assert.Contains(contract.Number, html, StringComparison.Ordinal);
        var text = Encoding.UTF8.GetString(await api.ExportDocumentAsync(privacy.Id, DocumentExportFormat.Text, new DocumentPrintOptions(DocumentLanguage.En)));
        Assert.Contains("1. Introduction", text, StringComparison.Ordinal);
    }
}
