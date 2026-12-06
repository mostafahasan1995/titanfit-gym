using System.Text;
using Gym.Client.Sample;
using Gym.Contracts;
using Gym.Domain;

namespace Gym.Tests.H3;

/// <summary>
/// The rules of H3 (docs/PLAN.md "Documents and contracts (H3)"): placeholders and how each is filled, the body markup, the
/// print model and its archive files, the contracts' dates and states, the signature checks and the ready templates.
/// </summary>
public sealed class DocumentRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 6);

    private static DocumentContext Context(Currency currency = Currency.Usd, decimal? salary = 180m) => new(
        new DocumentGymInfo("TitanFit", "نادي تايتن فت الرياضي", "دمشق", "011 611 2233", "خالد الأحمد", "12345"),
        Today,
        new DocumentStaffInfo(
            7, "سارة منصور", "01234567890", "0944000002", new DateOnly(2026, 3, 1), "Receptionist", "موظف استقبال", salary, currency, 20m, currency, 208,
            "Staff – morning", "الموظفون – صباحي", new TimeOnly(7, 0), new TimeOnly(15, 0), DayOfWeek.Friday, 16),
        new DocumentMemberInfo(Guid.NewGuid(), "سامي عمر حداد", 231, "0933000000", "09876543210"),
        new DocumentContractInfo("C-00007", new DateOnly(2027, 1, 1), new DateOnly(2027, 12, 31), 12, 3));

    [Fact]
    public void A_known_placeholder_takes_its_value_a_missing_one_a_blank_line_and_an_unknown_one_stays()
    {
        var values = new Dictionary<string, string?> { ["staff.name"] = "Sara", ["gym.address"] = null };
        Assert.Equal("Sara / " + DocumentText.Blank + " / {{unknown.key}}", DocumentText.Resolve("{{staff.name}} / {{ gym.address }} / {{unknown.key}}", values));
        Assert.Equal(["staff.name", "gym.address", "unknown.key"], DocumentText.KeysIn("{{staff.name}} {{ gym.address }} {{staff.name}} {{unknown.key}}"));
        Assert.Equal("", DocumentText.Resolve((string?)null, values));
        Assert.Equal("no placeholders {single} {{ }}", DocumentText.Resolve("no placeholders {single} {{ }}", values));
    }

    [Fact]
    public void Every_placeholder_is_filled_in_arabic_and_english()
    {
        var ar = DocumentPlaceholders.Values(Context(), DocumentLanguage.Ar);
        var en = DocumentPlaceholders.Values(Context(), DocumentLanguage.En);
        Assert.Equal(DocumentPlaceholders.Keys.Order(), ar.Keys.Order());
        Assert.All(ar, p => Assert.False(string.IsNullOrWhiteSpace(p.Value), p.Key + " has no value"));
        Assert.Equal("نادي تايتن فت الرياضي", ar["gym.legal_name"]);
        Assert.Equal("06/12/2026", ar["today"]);
        Assert.Equal(("موظف استقبال", "Receptionist"), (ar["position.name"], en["position.name"]));
        Assert.Equal(("180", "دولار أمريكي", "US dollars"), (ar["salary"], ar["currency"], en["currency"]));
        Assert.Equal("20 دولار أمريكي", ar["allowance"]);
        Assert.Equal(("الموظفون – صباحي (07:00–15:00)", "Staff – morning (07:00–15:00)"), (ar["shift"], en["shift"]));
        Assert.Equal(("الجمعة", "Friday"), (ar["day_off"], en["day_off"]));
        Assert.Equal(("01/01/2027", "31/12/2027", "12"), (ar["contract.start"], ar["contract.end"], ar["contract.months"]));
        Assert.Equal(("12 شهرًا", "12 months", "3 أشهر", "31/03/2027"), (ar["contract.duration"], en["contract.duration"], ar["probation.duration"], ar["probation.end"]));
        Assert.Equal(("#00231", "16", "01/03/2026"), (ar["member.number"], ar["leave_days"], ar["staff.hired_on"]));
    }

    [Fact]
    public void Pounds_have_thousands_separators_and_a_salary_not_set_is_a_blank_line()
    {
        var syp = DocumentPlaceholders.Values(Context(Currency.Syp, 1_500_000m), DocumentLanguage.Ar);
        Assert.Equal(("1,500,000", "ليرة سورية"), (syp["salary"], syp["currency"]));
        Assert.Null(DocumentPlaceholders.Values(Context(salary: 0m), DocumentLanguage.Ar)["salary"]);
        Assert.Equal("12.5", DocumentPlaceholders.Money(12.5m));

        var noGym = DocumentPlaceholders.Values(new DocumentContext(new DocumentGymInfo("TitanFit"), Today), DocumentLanguage.En);
        Assert.Equal("TitanFit", noGym["gym.legal_name"]);
        Assert.Null(noGym["gym.address"]);
        Assert.Null(noGym["staff.name"]);
        Assert.Equal("Address: " + DocumentText.Blank, DocumentText.Resolve("Address: {{gym.address}}", noGym));
    }

    [Theory]
    [InlineData(1, "شهر واحد", "1 month")]
    [InlineData(2, "شهران", "2 months")]
    [InlineData(6, "6 أشهر", "6 months")]
    [InlineData(10, "10 أشهر", "10 months")]
    [InlineData(11, "11 شهرًا", "11 months")]
    [InlineData(24, "24 شهرًا", "24 months")]
    public void Durations_use_the_right_arabic_plural(int months, string ar, string en)
    {
        Assert.Equal(ar, DocumentPlaceholders.Duration(months, DocumentLanguage.Ar));
        Assert.Equal(en, DocumentPlaceholders.Duration(months, DocumentLanguage.En));
    }

    [Fact]
    public void The_managers_own_values_win_except_the_contract_dates()
    {
        var overrides = new Dictionary<string, string> { ["salary"] = "200", ["contract.start"] = "01/01/2000", ["unknown"] = "x", ["allowance"] = " " };
        var values = DocumentPlaceholders.Values(Context(), DocumentLanguage.Ar, overrides);
        Assert.Equal("200", values["salary"]);
        Assert.Equal("01/01/2027", values["contract.start"]);
        Assert.Equal("20 دولار أمريكي", values["allowance"]);
        Assert.False(values.ContainsKey("unknown"));
        Assert.True(DocumentPlaceholders.IsOverridable("salary"));
        Assert.False(DocumentPlaceholders.IsOverridable("probation.months"));
        Assert.False(DocumentPlaceholders.IsOverridable("not.a.key"));
        Assert.Equal("بدون فترة تجربة", DocumentPlaceholders.Values(Context() with { Contract = Context().Contract! with { ProbationMonths = 0 } }, DocumentLanguage.Ar)["probation.duration"]);
    }

    [Fact]
    public void A_body_is_paragraphs_and_bullets_with_bold_runs()
    {
        var blocks = DocumentRender.Blocks("First line with **bold** text.\r\n\r\n- a bullet\n• another **one**\n  - indented bullet\nLast **open bold");
        Assert.Equal(
            [PrintBlockKind.Paragraph, PrintBlockKind.Bullet, PrintBlockKind.Bullet, PrintBlockKind.Bullet, PrintBlockKind.Paragraph],
            blocks.Select(b => b.Kind));
        Assert.Equal([new PrintRunDto("First line with "), new PrintRunDto("bold", true), new PrintRunDto(" text.")], blocks[0].Runs);
        Assert.Equal("a bullet", blocks[1].Text);
        Assert.Equal([new PrintRunDto("another "), new PrintRunDto("one", true)], blocks[2].Runs);
        Assert.Equal("indented bullet", blocks[3].Text);
        Assert.Equal([new PrintRunDto("Last **open bold")], blocks[4].Runs);
        Assert.Empty(DocumentRender.Blocks(null));
        Assert.Equal([new PrintRunDto("all bold", true)], DocumentRender.Runs("**all bold**"));
    }

    [Fact]
    public void The_print_model_numbers_the_sections_and_the_archive_files_are_utf8()
    {
        var sections = DocumentText.Resolve(
            [new DocumentSection("الطرفان", "- **الموظف:** {{staff.name}}\nنص <مهم> & أخير"), new DocumentSection("المدة", "من {{contract.start}}")],
            DocumentPlaceholders.Values(Context(), DocumentLanguage.Ar));
        var print = DocumentRender.Print(new DocumentPrintInput(
            DocumentCodes.EmploymentContract, "عقد عمل", DocumentLanguage.Ar, Context().Gym, sections,
            DocumentRender.ContractSignatures(Context(), DocumentLanguage.Ar, SampleSignature.Png(), null, Today, false),
            "عقد رقم C-00007", "TitanFit · عقد عمل · C-00007", true, DocumentRender.Label("draft", DocumentLanguage.Ar), new DateTime(2026, 12, 6, 9, 0, 0, DateTimeKind.Utc)));

        Assert.True(print.RightToLeft);
        Assert.Equal([1, 2], print.Sections.Select(s => s.Number));
        Assert.Equal("الموظف: سارة منصور", print.Sections[0].Blocks[0].Text);
        Assert.Equal(("employee", "سارة منصور", "employer", "خالد الأحمد"), (print.Signatures[0].Role, print.Signatures[0].Name, print.Signatures[1].Role, print.Signatures[1].Name));
        Assert.Equal("صفحة {page} من {pages}", print.Footer.PageLabel);
        Assert.Equal("مسودة", print.Watermark);
        Assert.True(print.Header.ShowLogo);

        var html = Encoding.UTF8.GetString(DocumentRender.Export(print, DocumentExportFormat.Html));
        Assert.Contains("dir=\"rtl\"", html, StringComparison.Ordinal);
        Assert.Contains("<li><strong>الموظف:</strong> سارة منصور</li>", html, StringComparison.Ordinal);
        Assert.Contains("نص &lt;مهم&gt; &amp; أخير", html, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,", html, StringComparison.Ordinal);
        Assert.Contains("@page { size: A4;", html, StringComparison.Ordinal);

        var text = DocumentRender.Export(print, DocumentExportFormat.Text);
        Assert.Equal(Encoding.UTF8.GetPreamble(), text[..3]);
        Assert.Contains("1. الطرفان", Encoding.UTF8.GetString(text), StringComparison.Ordinal);
        Assert.Equal("employment_contract-C-00007-ar.html", DocumentRender.FileName(print, DocumentExportFormat.Html));
        Assert.Equal("text/plain; charset=utf-8", DocumentRender.ContentType(DocumentExportFormat.Text));
    }

    [Fact]
    public void Signature_boxes_follow_the_document_and_its_subject()
    {
        var context = Context();
        Assert.Equal(["employee", "employer"], DocumentRender.SignaturesFor(DocumentCodes.EmploymentContract, DocumentAudience.Staff, context, DocumentLanguage.En).Select(s => s.Role));
        Assert.Equal("member", Assert.Single(DocumentRender.SignaturesFor(DocumentCodes.MemberTerms, DocumentAudience.Members, context with { Staff = null }, DocumentLanguage.En)).Role);
        Assert.Equal("staff", Assert.Single(DocumentRender.SignaturesFor(DocumentCodes.CompanyPolicy, DocumentAudience.Staff, context with { Member = null }, DocumentLanguage.En)).Role);
        Assert.Empty(DocumentRender.SignaturesFor(DocumentCodes.PrivacyPolicy, DocumentAudience.Everyone, new DocumentContext(context.Gym, Today), DocumentLanguage.En));
        var blank = Assert.Single(DocumentRender.SignaturesFor(DocumentCodes.MemberTerms, DocumentAudience.Members, new DocumentContext(context.Gym, Today), DocumentLanguage.Ar));
        Assert.Equal("المشترك", blank.Label);
        Assert.Null(blank.Name);
    }

    [Fact]
    public void A_contract_ends_the_day_before_its_months_are_over_and_its_probation_likewise()
    {
        Assert.Equal(new DateOnly(2027, 12, 31), ContractRules.EndDate(new DateOnly(2027, 1, 1), 12));
        Assert.Equal(new DateOnly(2027, 6, 14), ContractRules.EndDate(new DateOnly(2026, 12, 15), 6));
        Assert.Equal(new DateOnly(2027, 3, 31), ContractRules.ProbationEnd(new DateOnly(2027, 1, 1), 3));
        Assert.Null(ContractRules.ProbationEnd(new DateOnly(2027, 1, 1), 0));
        Assert.Equal(new DateOnly(2028, 1, 1), ContractRules.RenewalStart(new DateOnly(2027, 12, 31)));
        Assert.Equal("C-00042", ContractRules.NumberOf(42));
        Assert.Equal("invalid_contract", Assert.Throws<DomainException>(() => ContractRules.Check(0, 0)).Code);
        Assert.Equal("invalid_contract", Assert.Throws<DomainException>(() => ContractRules.Check(121, 0)).Code);
        Assert.Equal("invalid_contract", Assert.Throws<DomainException>(() => ContractRules.Check(12, 13)).Code);
        ContractRules.Check(120, 12);
    }

    [Fact]
    public void A_contract_state_follows_its_dates_signature_renewal_and_end()
    {
        var start = new DateOnly(2026, 1, 1);
        var end = new DateOnly(2026, 12, 31);
        ContractStatus On(DateOnly day, bool signed = true, DateOnly? terminated = null, bool renewed = false) =>
            ContractRules.StatusOf(new ContractFacts(start, end, signed, terminated, renewed), day, 30);

        Assert.Equal(ContractStatus.Draft, On(new DateOnly(2026, 6, 1), signed: false));
        Assert.Equal(ContractStatus.Signed, On(new DateOnly(2025, 12, 20)));
        Assert.Equal(ContractStatus.Active, On(start));
        Assert.Equal(ContractStatus.Active, On(end.AddDays(-31)));
        Assert.Equal(ContractStatus.Expiring, On(end.AddDays(-30)));
        Assert.Equal(ContractStatus.Expiring, On(end));
        Assert.Equal(ContractStatus.Expired, On(end.AddDays(1)));
        Assert.Equal(ContractStatus.Renewed, On(end.AddDays(-10), renewed: true));
        Assert.Equal(ContractStatus.Renewed, On(end.AddDays(5), renewed: true));
        Assert.Equal(ContractStatus.Terminated, On(new DateOnly(2026, 6, 1), terminated: new DateOnly(2026, 5, 1), renewed: true));
        Assert.Equal(ContractStatus.Expiring, ContractRules.StatusOf(new ContractFacts(start, end, true), end, 0));
        Assert.Equal(ContractStatus.Active, ContractRules.StatusOf(new ContractFacts(start, end, true), end.AddDays(-1), 0));

        Assert.Equal(30, ContractRules.DaysLeft(new ContractFacts(start, end, true), end.AddDays(-30)));
        Assert.Equal(-2, ContractRules.DaysLeft(new ContractFacts(start, end, true), end.AddDays(2)));
        Assert.Null(ContractRules.DaysLeft(new ContractFacts(start, end, false), end));
        Assert.Null(ContractRules.DaysLeft(new ContractFacts(start, end, true, end), end));
    }

    [Fact]
    public void A_signature_is_a_png_of_at_most_200_kb()
    {
        var png = SampleSignature.Png();
        Assert.True(ContractRules.IsPng(png));
        ContractRules.CheckSignature(png);
        ContractRules.CheckSignature(null);
        Assert.Equal("invalid_signature", Assert.Throws<DomainException>(() => ContractRules.CheckSignature([0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0])).Code);
        var large = new byte[ContractRules.MaxSignatureBytes + 1];
        png.CopyTo(large, 0);
        Assert.Equal("signature_too_large", Assert.Throws<DomainException>(() => ContractRules.CheckSignature(large)).Code);
    }

    [Fact]
    public void Sections_are_tidied_and_limited()
    {
        var cleaned = DocumentText.Clean([new(" Title ", " body\r\nline 2 "), new("", "  "), new("Only title", "")]);
        Assert.Equal([new DocumentSection("Title", "body\nline 2"), new DocumentSection("Only title", "")], cleaned);
        Assert.Empty(DocumentText.Clean(null));
        Assert.Equal("invalid_template", Assert.Throws<DomainException>(() => DocumentText.Clean(Enumerable.Range(0, 101).Select(i => new DocumentSection("t", "b")).ToList())).Code);
        Assert.Equal("invalid_template", Assert.Throws<DomainException>(() => DocumentText.Clean([new("t", new string('x', 20_001))])).Code);
    }

    [Fact]
    public void The_four_ready_templates_are_bilingual_and_use_only_known_placeholders()
    {
        Assert.Equal(DocumentCodes.All, DocumentDefaults.All.Select(d => d.Code));
        foreach (var d in DocumentDefaults.All)
        {
            Assert.NotEmpty(d.SectionsAr);
            Assert.Equal(d.SectionsAr.Count, d.SectionsEn.Count);
            Assert.All(d.SectionsAr.Concat(d.SectionsEn), s => Assert.False(string.IsNullOrWhiteSpace(s.Title) || string.IsNullOrWhiteSpace(s.Body), d.Code));
            Assert.All(d.SectionsAr, s => Assert.Contains(s.Title, c => c is >= '؀' and <= 'ۿ'));
            Assert.Empty(DocumentText.KeysIn(d.SectionsAr.Concat(d.SectionsEn)).Where(k => !DocumentPlaceholders.Keys.Contains(k)));
            Assert.Equal(DocumentText.KeysIn(d.SectionsAr).Order(), DocumentText.KeysIn(d.SectionsEn).Order());
            Assert.Equal(d.SectionsAr, DocumentText.Clean(d.SectionsAr));
            Assert.False(string.IsNullOrWhiteSpace(d.DescriptionAr + d.DescriptionEn));
        }

        var contract = DocumentText.KeysIn(DocumentDefaults.For(DocumentCodes.EmploymentContract)!.SectionsAr);
        foreach (var key in new[] { "gym.legal_name", "gym.address", "staff.name", "staff.national_no", "position.name", "salary", "currency", "shift", "day_off", "contract.start", "contract.end", "contract.duration", "probation.duration", "leave_days" })
        {
            Assert.Contains(key, contract);
        }

        Assert.Contains("member.name", DocumentText.KeysIn(DocumentDefaults.For(DocumentCodes.MemberTerms)!.SectionsAr));
        var privacy = string.Join("\n", DocumentDefaults.For(DocumentCodes.PrivacyPolicy)!.SectionsEn.Select(s => s.Body));
        Assert.Contains("not a picture of the finger", privacy, StringComparison.Ordinal);
        Assert.Contains("encrypted", privacy, StringComparison.Ordinal);
        var policy = string.Join("\n", DocumentDefaults.For(DocumentCodes.CompanyPolicy)!.SectionsEn.Select(s => s.Body));
        Assert.Contains("**Final warning.**", policy, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(DocumentDefaults.LegalNoteAr + DocumentDefaults.LegalNoteEn));
        Assert.Null(DocumentDefaults.For("nope"));
    }

    [Fact]
    public void The_permission_catalog_has_the_documents_group()
    {
        Assert.Equal(PermissionCatalog.GroupDocuments, PermissionCatalog.ByName[PermissionNames.Documents].Group);
        Assert.Equal(PermissionApp.Admin, PermissionCatalog.ByName[PermissionNames.DocumentsContracts].App);
        Assert.Equal(SyncScopeNames.Reception, SyncOpKinds.ScopeOf(SyncOpKinds.DocumentAccept));
    }
}
