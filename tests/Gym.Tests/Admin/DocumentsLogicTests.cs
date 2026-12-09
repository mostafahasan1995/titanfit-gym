using Gym.Admin;
using Gym.Admin.Logic;
using Gym.Admin.Pages;
using Gym.Client;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;
using Gym.UI;
using Gym.UI.Controls;

namespace Gym.Tests.Admin;

/// <summary>
/// The Admin app's documents and contracts screens (H3): the editor's text tools, the live preview, the contracts' states,
/// actions, forms and own values, the acceptances list, the document settings, the signature image, the errors and the
/// sidebar group. On the sample data where the screens use it.
/// </summary>
public sealed class DocumentsLogicTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static string Plain(string text) => text.Replace(BidiText.Lrm.ToString(), "", StringComparison.Ordinal).Replace(BidiText.Rlm.ToString(), "", StringComparison.Ordinal);

    // The editor's text tools

    [Fact]
    public void A_placeholder_goes_where_the_caret_is_or_replaces_the_selection()
    {
        Assert.Equal("{{staff.name}}", TemplateEditing.Placeholder("staff.name"));
        var at = TemplateEditing.Insert("Name: .", 6, 0, "{{staff.name}}");
        Assert.Equal(new TextEdit("Name: {{staff.name}}.", 20, 0), at);
        var replaced = TemplateEditing.Insert("Name: X.", 6, 1, "{{staff.name}}");
        Assert.Equal("Name: {{staff.name}}.", replaced.Text);
        Assert.Equal("{{today}}", TemplateEditing.Insert(null, 5, 3, "{{today}}").Text);
    }

    [Fact]
    public void Bold_wraps_the_selected_words_and_takes_the_markers_away_again()
    {
        var bold = TemplateEditing.Bold("No refunds once started.", 0, 10);
        Assert.Equal("**No refunds** once started.", bold.Text);
        Assert.Equal((0, 14), (bold.SelectionStart, bold.SelectionLength));

        var back = TemplateEditing.Bold(bold.Text, bold.SelectionStart, bold.SelectionLength);
        Assert.Equal("No refunds once started.", back.Text);

        var inside = TemplateEditing.Bold("**No refunds** once", 2, 10);
        Assert.Equal("No refunds once", inside.Text);

        // Spaces stay outside the markers; a bullet keeps its "- ".
        Assert.Equal(" **word** ", TemplateEditing.Bold(" word ", 0, 6).Text);
        Assert.Equal("- **first**\n- **second**", TemplateEditing.Bold("- first\n- second", 0, 16).Text);

        // No selection: four markers with the caret between them.
        var empty = TemplateEditing.Bold("ab", 1, 0);
        Assert.Equal(new TextEdit("a****b", 3, 0), empty);

        // What the print shows.
        Assert.Equal([new PrintRunDto("No refunds", true), new PrintRunDto(" once started.")], DocumentRender.Runs(bold.Text));
    }

    [Fact]
    public void Bullet_makes_the_selected_lines_a_list_and_back()
    {
        var text = "Rules:\nBring a towel\nNo shoes on the mats\nThanks";
        var start = text.IndexOf("Bring", StringComparison.Ordinal);
        var end = text.IndexOf("mats", StringComparison.Ordinal) + 4;
        var listed = TemplateEditing.Bullet(text, start, end - start);
        Assert.Equal("Rules:\n- Bring a towel\n- No shoes on the mats\nThanks", listed.Text);
        Assert.Equal(DocumentRender.Blocks(listed.Text).Select(b => b.Kind), [PrintBlockKind.Paragraph, PrintBlockKind.Bullet, PrintBlockKind.Bullet, PrintBlockKind.Paragraph]);

        var back = TemplateEditing.Bullet(listed.Text, listed.SelectionStart, listed.SelectionLength);
        Assert.Equal(text, back.Text);

        // The caret on an empty line starts a bullet there.
        var single = TemplateEditing.Bullet("a\n\nb", 2, 0);
        Assert.Equal("a\n- \nb", single.Text);
        Assert.Equal(4, single.SelectionStart);

        // Some lines bullets already: all become bullets.
        Assert.Equal("- x\n- y", TemplateEditing.Bullet("- x\ny", 0, 5).Text);
        Assert.True(TemplateEditing.IsBullet("  • dot"));
    }

    [Fact]
    public void The_editor_finds_unknown_values_unsaved_changes_and_limits()
    {
        DocumentSection[] sections = [new("Title {{gym.name}}", "Hello {{member.birthday}} and {{ staff.name }}")];
        Assert.Equal(["member.birthday"], TemplateEditing.Unknown(sections));

        Assert.True(TemplateEditing.Same([new("A ", "x\r\ny "), new("", "")], [new("A", "x\ny")]));
        Assert.False(TemplateEditing.Same([new("A", "x")], [new("A", "y")]));

        DocumentSection[] ok = [new("A", "text")];
        Assert.Null(TemplateEditing.Problem("Terms", "الشروط", ok, ok));
        Assert.Equal(TemplatesText.NamesRequired, TemplateEditing.Problem(" ", "الشروط", ok, ok));
        Assert.Equal(TemplatesText.TextRequired, TemplateEditing.Problem("Terms", "الشروط", ok, [new(" ", " ")]));
        Assert.Equal(TemplatesText.TooLong, TemplateEditing.Problem("Terms", "الشروط", [new(new string('x', 201), "")], ok));
        Assert.Equal(TemplatesText.TooLong, TemplateEditing.Problem("Terms", "الشروط", ok, Enumerable.Range(0, 101).Select(i => new DocumentSection("S" + i, "b")).ToList()));
        Assert.Equal(TemplatesText.NameTooLong, TemplateEditing.Problem(new string('n', 129), "الشروط", ok, ok));

        Assert.Equal(["b", "a", "c"], TemplateEditing.Move(["a", "b", "c"], 1, -1));
        Assert.Equal(["a", "b", "c"], TemplateEditing.Move(["a", "b", "c"], 2, 1));
        Assert.Equal(["a", "b", "c"], TemplateEditing.Move(["a", "b", "c"], 5, 1));
    }

    // The live preview

    [Fact]
    public void The_preview_fills_the_gym_from_the_settings_and_the_rest_from_the_examples()
    {
        var settings = new DocumentSettingsDto("TitanFit", "نادي تايتن فت الرياضي", "دمشق – المزة", "011 611 2233", "خالد الأحمد", null);
        var ar = DocumentPreview.Values(settings, Today, DocumentLanguage.Ar);
        Assert.Equal("نادي تايتن فت الرياضي", ar[DocumentPlaceholders.GymLegalName]);
        Assert.Equal("06/12/2026", ar[DocumentPlaceholders.Today]);
        Assert.Null(ar[DocumentPlaceholders.GymRegistrationNo]); // a gym detail not set prints as a line to fill
        Assert.Equal("سارة منصور", ar[DocumentPlaceholders.StaffName]);
        Assert.Equal("Sara Mansour", DocumentPreview.Values(settings, Today, DocumentLanguage.En)[DocumentPlaceholders.StaffName]);

        var noLegal = DocumentPreview.Values(settings with { LegalName = null, GymName = " " }, Today, DocumentLanguage.En);
        Assert.Equal(GymSettings.DefaultGymName, noLegal[DocumentPlaceholders.GymLegalName]);
    }

    [Fact]
    public async Task The_preview_of_an_unsaved_text_reads_like_the_print()
    {
        var api = new SampleGymApi(Today);
        var templates = await api.GetDocumentTemplatesAsync();
        var settings = await api.GetDocumentSettingsAsync();
        var contract = templates.Single(t => t.IsContract);
        var detail = await api.GetDocumentTemplateAsync(contract.Id);
        var sections = detail.SectionsAr.Append(new DocumentSection("بند **جديد**", "- الراتب {{salary}} {{currency}}\nنص عادي")).ToList();

        var print = DocumentPreview.Build(contract, "عقد عمل", sections, DocumentLanguage.Ar, settings, Today, contract.CurrentVersion + 1);
        Assert.True(print.RightToLeft);
        Assert.Equal("عقد عمل", print.Title);
        Assert.Equal("الإصدار " + (contract.CurrentVersion + 1), print.Header.Reference);
        Assert.Equal(sections.Count, print.Sections.Count);
        Assert.DoesNotContain(print.Sections.SelectMany(s => s.Blocks).SelectMany(b => b.Runs), r => r.Text.Contains("{{", StringComparison.Ordinal));
        var added = print.Sections[^1];
        Assert.Equal(PrintBlockKind.Bullet, added.Blocks[0].Kind);
        Assert.Contains("180", added.Blocks[0].Text, StringComparison.Ordinal);
        Assert.Equal(["employee", "employer"], print.Signatures.Select(s => s.Role));
        Assert.Equal("سارة منصور", print.Signatures[0].Name);
        Assert.Equal(settings.ManagerName, print.Signatures[1].Name);

        var terms = templates.Single(t => t.Code == DocumentCodes.MemberTerms);
        var termsPrint = DocumentPreview.Build(terms, "", [new("A", "b")], DocumentLanguage.En, settings, Today, 3);
        Assert.Equal(terms.NameEn, termsPrint.Title);
        Assert.False(termsPrint.RightToLeft);
        Assert.Equal(["member"], termsPrint.Signatures.Select(s => s.Role));
        Assert.Null(termsPrint.Signatures[0].Name);
        Assert.Equal("Page 2 of 5", DocumentPreview.PageLabel(termsPrint.Footer.PageLabel, 2, 5));
        Assert.Equal("صفحة 1 من 3", DocumentPreview.PageLabel(print.Footer.PageLabel, 1, 3));
        Assert.Equal("member_terms-Version3-en", DocumentPreview.JobName(termsPrint));
    }

    [Fact]
    public void The_value_chips_offer_what_each_template_can_fill()
    {
        Assert.Equal(
            [DocumentPlaceholders.GroupStaff, DocumentPlaceholders.GroupContract, DocumentPlaceholders.GroupGym, DocumentPlaceholders.GroupGeneral],
            DocumentPreview.Groups(DocumentCodes.EmploymentContract));
        Assert.DoesNotContain(DocumentPlaceholders.GroupStaff, DocumentPreview.Groups(DocumentCodes.MemberTerms));
        Assert.DoesNotContain(DocumentPlaceholders.GroupContract, DocumentPreview.Groups(DocumentCodes.CompanyPolicy));

        var chips = DocumentPreview.Chips(DocumentPlaceholders.All, DocumentPreview.Groups(DocumentCodes.MemberTerms));
        Assert.Equal(DocumentPlaceholders.GroupMember, chips[0].Group);
        Assert.Contains(chips[0].Items, p => p.Key == DocumentPlaceholders.MemberName);
        Assert.All(chips.SelectMany(c => c.Items), p => Assert.False(string.IsNullOrWhiteSpace(p.LabelAr)));
        Assert.Equal(TemplatesText.GroupMember, DocumentPreview.GroupName(DocumentPlaceholders.GroupMember));
        Assert.Equal("اسم الموظف الكامل", DocumentPreview.Label(DocumentPlaceholders.All.Single(p => p.Key == DocumentPlaceholders.StaffName), AppLanguage.Arabic));
    }

    [Fact]
    public void The_header_keeps_phone_numbers_in_order_in_Arabic_and_the_signature_lines_say_how()
    {
        var header = new PrintHeaderDto("TitanFit", "نادي تايتن فت", "دمشق", "011 611 2233", "12345", true, "الإصدار 3");
        var ar = DocumentPreview.HeaderMeta(header, DocumentLanguage.Ar);
        Assert.Contains(BidiText.Lrm.ToString(), ar, StringComparison.Ordinal);
        Assert.Equal("دمشق · هاتف 011 611 2233 · سجل تجاري 12345", Plain(ar));
        Assert.Equal("Damascus · Phone 011 611 2233", DocumentPreview.HeaderMeta(header with { Address = "Damascus", RegistrationNo = null }, DocumentLanguage.En));

        var paper = DocumentPreview.SignatureLines(new PrintSignatureDto("employee", "Employee", "Sara", null, new DateOnly(2026, 12, 3), OnPaper: true), DocumentLanguage.En);
        Assert.Equal(("Name: Sara", "Signed on paper on 03/12/2026"), paper);
        var screen = DocumentPreview.SignatureLines(new PrintSignatureDto("employee", "Employee", "Sara", [1], new DateOnly(2026, 12, 3)), DocumentLanguage.En);
        Assert.Equal("Date: 03/12/2026", screen.Day);
        var blank = DocumentPreview.SignatureLines(new PrintSignatureDto("member", "Member", null), DocumentLanguage.En);
        Assert.Equal("Date: " + DocumentText.Blank, blank.Day);
        Assert.StartsWith("Name: " + DocumentText.Blank, blank.Name, StringComparison.Ordinal);
    }

    // Staff contracts

    [Fact]
    public void Every_state_has_its_own_name_and_a_colour_with_meaning()
    {
        Assert.Equal(7, ContractView.States.Count);
        Assert.Equal(7, ContractView.States.Select(s => ContractView.Name(s).En).Distinct().Count());
        Assert.Equal(7, ContractView.States.Select(s => ContractView.Name(s).Ar).Distinct().Count());
        Assert.Equal(PillTone.Warning, ContractView.Tone(ContractStatus.Expiring));
        Assert.Equal(PillTone.Bad, ContractView.Tone(ContractStatus.Expired));
        Assert.Equal(PillTone.Good, ContractView.Tone(ContractStatus.Active));
        Assert.Equal(PillTone.Neutral, ContractView.Tone(ContractStatus.Draft));
    }

    [Fact]
    public async Task The_sample_contracts_read_right_in_every_state()
    {
        var api = new SampleGymApi(Today);
        var all = await api.GetStaffContractsAsync();
        Assert.Equal(ContractView.States.ToHashSet(), all.Select(c => c.Status).ToHashSet());
        string Days(ContractStatus s) => ContractView.Days(all.First(c => c.Status == s), Today, AppLanguage.English);

        Assert.StartsWith("Starts in", Days(ContractStatus.Draft), StringComparison.Ordinal);
        Assert.Equal("Starts in 10 days", Days(ContractStatus.Signed));
        Assert.EndsWith("left", Days(ContractStatus.Active), StringComparison.Ordinal);
        Assert.StartsWith("Ends in", Days(ContractStatus.Expiring), StringComparison.Ordinal);
        Assert.StartsWith("Ended", Days(ContractStatus.Expired), StringComparison.Ordinal);
        Assert.StartsWith("Renewed", Days(ContractStatus.Renewed), StringComparison.Ordinal);
        Assert.StartsWith("Ended early on", Days(ContractStatus.Terminated), StringComparison.Ordinal);
        Assert.StartsWith("انتهى منذ", ContractView.Days(all.First(c => c.Status == ContractStatus.Expired), Today, AppLanguage.Arabic), StringComparison.Ordinal);

        var draft = all.First(c => c.Status == ContractStatus.Draft);
        Assert.Equal(new ContractActions(true, true, true, false, false, false), ContractView.Actions(draft));
        var active = all.First(c => c.Status == ContractStatus.Active);
        Assert.Equal(new ContractActions(false, false, false, true, false, true), ContractView.Actions(active));
        var expiring = all.First(c => c.Status == ContractStatus.Expiring);
        Assert.True(ContractView.Actions(expiring).OpenRenewal); // its draft renewal exists
        Assert.False(ContractView.Actions(expiring).Renew);
        var expired = all.First(c => c.Status == ContractStatus.Expired);
        Assert.Equal(new ContractActions(false, false, false, true, false, false), ContractView.Actions(expired));
        Assert.Equal(new ContractActions(false, false, false, false, false, false), ContractView.Actions(all.First(c => c.Status == ContractStatus.Terminated)));

        var counts = ContractView.Counts(all);
        Assert.Equal(all.Count, counts.Values.Sum());
        Assert.Equal(2, counts[ContractStatus.Draft]); // the draft and the expiring contract's renewal
        Assert.All(ContractView.Filter(all, ContractStatus.Draft, null), c => Assert.Equal(ContractStatus.Draft, c.Status));
        var his = ContractView.Filter(all, null, expiring.StaffId);
        Assert.Equal(2, his.Count);
        Assert.True(his[0].StartDate > his[1].StartDate);

        Assert.Equal("Signed on paper on " + DateText.ShortDate(expiring.SignedOn!.Value, AppLanguage.English), ContractView.Signed(expiring, AppLanguage.English));
        Assert.Null(ContractView.Signed(draft, AppLanguage.English));
        Assert.Contains("→", ContractView.Period(active, AppLanguage.English), StringComparison.Ordinal);
    }

    [Fact]
    public void A_contract_number_stays_left_to_right_inside_an_Arabic_sentence()
    {
        Assert.Equal("C-12475", ContractView.NumberText("C-12475", AppLanguage.English));
        Assert.Equal("\u200EC\u200E-\u200E12475\u200F", ContractView.NumberText("C-12475", AppLanguage.Arabic));
        Assert.Contains("\u200EC\u200E-\u200E12475\u200F", ContractsText.SignTitle.Format(AppLanguage.Arabic, ContractView.NumberText("C-12475", AppLanguage.Arabic), "x"));
    }

    [Fact]
    public async Task A_new_contract_starts_after_the_last_one_or_today_with_probation()
    {
        var api = new SampleGymApi(Today);
        var all = await api.GetStaffContractsAsync();
        var active = all.First(c => c.Status == ContractStatus.Active);
        var after = ContractView.NewDefaults(all.Where(c => c.StaffId == active.StaffId), Today);
        Assert.Equal((active.EndDate.AddDays(1), active.Months, 0), after);
        Assert.Equal((Today, 12, 3), ContractView.NewDefaults([], Today));
        var expired = all.First(c => c.Status == ContractStatus.Expired);
        Assert.Equal((Today, 12, 0), ContractView.NewDefaults([expired], Today));
    }

    [Theory]
    [InlineData("12", 12, false)]
    [InlineData(" 1 ", 1, false)]
    [InlineData("120", 120, false)]
    [InlineData("0", null, true)]
    [InlineData("121", null, true)]
    [InlineData("6.5", null, true)]
    [InlineData("", null, true)]
    public void Contract_months_are_1_to_120(string text, int? months, bool error)
    {
        var (value, problem) = ContractView.Months(text);
        Assert.Equal(months, value);
        Assert.Equal(error, problem is not null);
    }

    [Fact]
    public void Probation_is_0_to_12_months_and_the_end_day_shows_while_typing()
    {
        Assert.Equal(0, ContractView.Probation("").Value);
        Assert.Null(ContractView.Probation("").Error);
        Assert.Equal(3, ContractView.Probation("3").Value);
        Assert.NotNull(ContractView.Probation("13").Error);

        var start = new DateOnly(2026, 1, 1);
        Assert.Equal("Ends on 31 Dec 2026 (12 months) · probation until 31 Mar 2026", Plain(ContractView.EndsLine(start, 12, 3, AppLanguage.English)));
        Assert.EndsWith("no probation", ContractView.EndsLine(start, 6, 0, AppLanguage.English), StringComparison.Ordinal);
        Assert.Equal(ContractsText.EndsUnknown.En, ContractView.EndsLine(start, null, 3, AppLanguage.English));
        Assert.Contains("كانون الأول", ContractView.EndsLine(start, 12, 0, AppLanguage.Arabic), StringComparison.Ordinal);

        Assert.Equal(DocumentErrors.SignatureRequired, ContractView.SignProblem(ContractSignMethod.OnScreen, false, false));
        Assert.Null(ContractView.SignProblem(ContractSignMethod.OnScreen, true, false));
        Assert.Null(ContractView.SignProblem(ContractSignMethod.Paper, false, false));
    }

    [Fact]
    public async Task A_drafts_own_values_show_beside_the_data_and_only_filled_ones_are_sent()
    {
        var api = new SampleGymApi(Today);
        var draft = (await api.GetStaffContractsAsync(status: ContractStatus.Draft)).First(c => c.PreviousContractId is null);
        var detail = await api.GetStaffContractAsync(draft.Id);
        var rows = ContractView.ValueRows(detail, DocumentPlaceholders.All, AppLanguage.Arabic);

        Assert.DoesNotContain(rows, r => r.Key.StartsWith("contract.", StringComparison.Ordinal) || r.Key.StartsWith("probation.", StringComparison.Ordinal));
        var allowance = Assert.Single(rows, r => r.Key == DocumentPlaceholders.Allowance);
        Assert.Equal("15 دولار أمريكي", allowance.Own);
        Assert.Equal("15 دولار أمريكي", allowance.Now);
        Assert.Contains(rows, r => r.Key == DocumentPlaceholders.StaffName && r.Own is null && r.Now.Length > 0);
        Assert.Equal(rows.Select(r => r.Key), DocumentPlaceholders.All.Select(p => p.Key).Where(k => rows.Any(r => r.Key == k)));

        var sent = ContractView.Overrides([("salary", " 200 "), ("allowance", ""), ("shift", null)]);
        var only = Assert.Single(sent);
        Assert.Equal(("salary", "200"), (only.Key, only.Value));
    }

    // Acceptances

    [Fact]
    public async Task The_acceptances_filter_by_people_template_older_versions_and_name()
    {
        var api = new SampleGymApi(Today);
        var all = await api.GetAcceptancesAsync();
        var members = AcceptanceList.Filter(all, AcceptanceAudience.Members, null, false, null);
        var staff = AcceptanceList.Filter(all, AcceptanceAudience.Staff, null, false, null);
        Assert.NotEmpty(members);
        Assert.NotEmpty(staff);
        Assert.All(members, a => Assert.NotNull(a.MemberId));
        Assert.All(staff, a => Assert.NotNull(a.StaffId));
        Assert.Equal(all.Count, members.Count + staff.Count);

        var older = AcceptanceList.Filter(all, AcceptanceAudience.All, null, true, null);
        Assert.NotEmpty(older);
        Assert.All(older, a => Assert.False(a.IsCurrentVersion));

        var terms = all.First(a => a.Code == DocumentCodes.MemberTerms).TemplateId;
        Assert.All(AcceptanceList.Filter(all, AcceptanceAudience.All, terms, false, null), a => Assert.Equal(terms, a.TemplateId));

        var someone = AcceptanceList.Person(members[0])!;
        Assert.All(AcceptanceList.Filter(all, AcceptanceAudience.All, null, false, someone[..3]), a => Assert.Contains(someone[..3], AcceptanceList.Person(a), StringComparison.CurrentCultureIgnoreCase));

        Assert.Equal(AcceptancesText.KindMember, AcceptanceList.Kind(members[0]));
        Assert.Equal("Version 3", AcceptanceList.Version(3, AppLanguage.English));
        Assert.Equal("الإصدار 3", AcceptanceList.Version(3, AppLanguage.Arabic));
        Assert.Equal(AcceptancesText.AtRenewal, AcceptanceList.ContextName(AcceptanceContext.Renewal));
        Assert.Matches(@"^\d+ acceptances · \d+ of an older version$", AcceptanceList.Summary(all, AppLanguage.English));
        Assert.Equal("0 acceptances", AcceptanceList.Summary([], AppLanguage.English));
    }

    [Fact]
    public async Task Staff_acknowledge_the_company_and_privacy_policies_and_see_where_they_stand()
    {
        var api = new SampleGymApi(Today);
        var templates = AcceptanceList.StaffTemplates(await api.GetDocumentTemplatesAsync());
        Assert.Equal([DocumentCodes.PrivacyPolicy, DocumentCodes.CompanyPolicy], templates.Select(t => t.Code));

        var acknowledged = (await api.GetAcceptancesAsync()).First(a => a.StaffId is not null && a.Code == DocumentCodes.CompanyPolicy && a.IsCurrentVersion);
        var standing = await api.GetAcceptanceStatusAsync(staffId: acknowledged.StaffId);
        var policy = standing.Single(s => s.Code == DocumentCodes.CompanyPolicy);
        Assert.StartsWith("Version 2 on", AcceptanceList.Standing(policy, AppLanguage.English), StringComparison.Ordinal);

        var nobody = standing.First() with { Latest = null };
        Assert.Equal(AcceptancesText.NotYet.En, AcceptanceList.Standing(nobody, AppLanguage.English));
        var olderOne = policy with { CurrentVersionId = -1 };
        Assert.StartsWith("Older:", AcceptanceList.Standing(olderOne, AppLanguage.English), StringComparison.Ordinal);
    }

    // Settings, signatures, errors

    [Fact]
    public void The_document_settings_keep_the_notice_in_range_and_empty_details_clear()
    {
        Assert.Equal(30, DocumentSettingsForm.NoticeDays("").Value);
        Assert.Equal(0, DocumentSettingsForm.NoticeDays("0").Value);
        Assert.Equal(365, DocumentSettingsForm.NoticeDays("365").Value);
        Assert.Null(DocumentSettingsForm.NoticeDays("365").Error);
        Assert.NotNull(DocumentSettingsForm.NoticeDays("366").Error);
        Assert.NotNull(DocumentSettingsForm.NoticeDays("-1").Error);

        var dto = DocumentSettingsForm.Build(" TitanFit ", "", " Damascus ", null, "Khaled", "  ", 20);
        Assert.Equal(new DocumentSettingsDto("TitanFit", "", "Damascus", "", "Khaled", "", 20), dto);
        Assert.Null(DocumentSettingsForm.Build(" ", null, null, null, null, null, 30).GymName); // the gym name is kept
    }

    [Fact]
    public void A_signature_is_saved_twice_the_screen_size_within_200_KB()
    {
        Assert.Equal(2.0, SignatureImage.Scale(300, 120));
        Assert.Equal(SignatureImage.MaxWidth / 1200, SignatureImage.Scale(1200, 100), 6);
        Assert.Equal(1.0, SignatureImage.Scale(0, 0));
        Assert.True(SignatureImage.Fits(SampleSignature.Png()));
        Assert.False(SignatureImage.Fits(null));
        Assert.False(SignatureImage.Fits([1, 2, 3]));
        Assert.False(SignatureImage.Fits([.. SampleSignature.Png(), .. new byte[ContractRules.MaxSignatureBytes]]));
    }

    [Theory]
    [InlineData("contract_signed")]
    [InlineData("contract_not_signed")]
    [InlineData("invalid_contract")]
    [InlineData("signature_required")]
    [InlineData("signature_too_large")]
    [InlineData("invalid_template")]
    [InlineData("invalid_setting")]
    [InlineData("contract_not_found")]
    public void Server_document_errors_have_their_own_messages(string code)
    {
        Assert.NotNull(DocumentErrors.For(code));
        var message = DocumentErrors.Describe(new GymApiException(System.Net.HttpStatusCode.Conflict, code, "server text"), AppLanguage.Arabic);
        Assert.NotEqual("server text", message);
        Assert.Contains(message, c => c is >= '؀' and <= 'ۿ');
    }

    // The sidebar

    [Fact]
    public void The_documents_pages_sit_with_the_staff_and_the_settings()
    {
        // v0.8 (owner, 2026-12-09): the staff contracts in Staff, the templates (and the acceptances) in Settings.
        var pages = AdminApp.Definition.Pages;
        Assert.Equal(AdminNav.Staff, pages.Single(p => p.Id == AdminDocuments.ContractsId).Group);
        Assert.Equal(AdminNav.Settings, pages.Single(p => p.Id == AdminDocuments.TemplatesId).Group);
        Assert.Equal(AdminNav.Settings, pages.Single(p => p.Id == AdminDocuments.AcceptancesId).Group);
        Assert.Equal(NavText.DocumentTemplates, pages.Single(p => p.Id == AdminDocuments.TemplatesId).Label);
        Assert.All(AdminDocuments.SmokeStates, s => Assert.Contains(pages, p => p.Id == s.PageId));
        Assert.Equal(AdminDocuments.SmokeStates.Count, AdminDocuments.SmokeStates.Select(s => s.Id).Distinct().Count());
        Assert.Equal(PermissionNames.DocumentsContracts, AdminDocuments.Permissions[AdminDocuments.ContractsId]);
        Assert.All(AdminDocuments.Permissions.Values, p => Assert.Contains(p, PermissionCatalog.Names));

        // The signing state changes the sample: it comes after every state that shows the draft.
        var ids = AdminDocuments.SmokeStates.Select(s => s.Id).ToList();
        Assert.True(ids.IndexOf("contracts-signed") > ids.IndexOf("contracts-sign"));
        Assert.True(ids.IndexOf("contracts-signed") > ids.IndexOf("contracts-print-draft"));
    }
}
