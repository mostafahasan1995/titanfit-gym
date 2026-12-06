using Gym.Client.Sample;
using Gym.IntegrationTests.Api;
using Xunit.Abstractions;

namespace Gym.IntegrationTests.Sync;

/// <summary>
/// H3 on a real Reception station (docs/PLAN.md "Documents and contracts (H3)"): the templates, their versions, the
/// document settings and the acceptances come to the PC; offline it prints a member's terms from its copy and records
/// acceptances (a new member's with a signature, a known member's, a staff acknowledgement) with the version it showed,
/// even when the manager changed the text meanwhile. After the sync the server has them with the PC's version and
/// station, the signature image stays on the server, and the PC holds exactly the server's rows.
/// </summary>
public sealed class DocumentSyncTests(ApiFactory fx, ITestOutputHelper output) : IClassFixture<ApiFactory>
{
    [Fact]
    public async Task A_reception_pc_records_acceptances_offline_with_the_version_it_showed_and_matches_the_server()
    {
        fx.Time.Set(TestTimeProvider.DefaultStart.AddDays(5));
        var admin = await fx.AdminAsync();
        var (_, receptionist) = await fx.StaffAsync(StaffRole.Reception);
        await admin.UpdateDocumentSettingsAsync(new DocumentSettingsDto(null, "Titan Fit LLC", "Damascus"));
        var known = await admin.NewMemberAsync();
        var templates = await admin.GetDocumentTemplatesAsync();
        var terms = templates.Single(t => t.Code == DocumentCodes.MemberTerms);
        var privacy = templates.Single(t => t.Code == DocumentCodes.PrivacyPolicy);
        var policy = templates.Single(t => t.Code == DocumentCodes.CompanyPolicy);
        var planId = await admin.PlanIdAsync(1);

        var station = await StationHarness.OpenAsync(fx, ModelScope.Reception, "Reception D");
        try
        {
            await station.LoginAsync(receptionist.Username!, ApiFactory.StaffPassword);
            var local = await station.Api.GetDocumentTemplatesAsync();
            Assert.Equal(DocumentCodes.All, local.Select(t => t.Code));
            Assert.Equal("Titan Fit LLC", (await station.Api.GetDocumentSettingsAsync()).LegalName);
            var shown = local.Single(t => t.Code == DocumentCodes.MemberTerms).CurrentVersionId;
            Assert.Equal(terms.CurrentVersionId, shown);
            station.Offline = true;

            // Meanwhile the manager edits the terms: a version this PC has not seen.
            var text = await admin.GetDocumentTemplateAsync(terms.Id);
            await admin.SaveDocumentTemplateAsync(terms.Id, new SaveDocumentTemplateRequest(
                terms.NameEn, terms.NameAr, [.. text.SectionsAr, new DocumentSection("بند جديد", "نص")], text.SectionsEn));

            // Offline: a new member accepts the terms with a signature, a known member the privacy policy, the receptionist the company policy.
            var created = await station.Api.CreateMemberAsync(new CreateMemberRequest("Offline", "Terms", NationalNo: TestData.NationalNo(), PlanId: planId));
            var png = SampleSignature.Png();
            var accepted = await station.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(
                terms.Id, MemberId: created.Id, Context: AcceptanceContext.Registration, Signature: png));
            Assert.Equal((shown, true, "Reception D", receptionist.FullName), (accepted.VersionId, accepted.HasSignature, accepted.Station, accepted.RecordedBy));
            Assert.Equal(png, await station.Api.GetAcceptanceSignatureAsync(accepted.Id));
            Assert.True((await station.Api.GetAcceptanceStatusAsync(memberId: created.Id)).Single(s => s.Code == DocumentCodes.MemberTerms).AcceptedCurrent);
            await station.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(privacy.Id, MemberId: known.Id, Context: AcceptanceContext.Renewal));
            await station.Api.RecordAcceptanceAsync(new AcceptDocumentRequest(policy.Id, StaffId: receptionist.Id));
            var print = await station.Api.PrintDocumentAsync(terms.Id, new DocumentPrintOptions(MemberId: created.Id));
            Assert.Equal("Titan Fit LLC", print.Header.LegalName);
            Assert.Contains(print.Sections.SelectMany(s => s.Blocks), b => b.Text.Contains("Offline", StringComparison.Ordinal));
            Assert.DoesNotContain(print.Sections, s => s.Title == "بند جديد");
            Assert.Equal(4, station.Api.Sync.PendingCount);

            station.Offline = false;
            Assert.True(await station.Api.Sync.SyncNowAsync());
            Assert.Equal(0, station.Api.Sync.PendingCount);
            Assert.Empty(station.Api.Sync.Attention);

            // The server keeps the version the member saw, the PC's name and who recorded it; the image stays on the server.
            var onServer = Assert.Single(await admin.GetAcceptancesAsync(memberId: created.Id));
            Assert.Equal((accepted.Id, shown, false, "Reception D", receptionist.FullName, true),
                (onServer.Id, onServer.VersionId, onServer.IsCurrentVersion, onServer.Station, onServer.RecordedBy, onServer.HasSignature));
            Assert.Equal(png, await admin.GetAcceptanceSignatureAsync(accepted.Id));
            Assert.Equal(DocumentCodes.PrivacyPolicy, Assert.Single(await admin.GetAcceptancesAsync(memberId: known.Id)).Code);
            Assert.Equal(DocumentCodes.CompanyPolicy, Assert.Single(await admin.GetAcceptancesAsync(staffId: receptionist.Id)).Code);

            // The PC now has the new version (the member is asked again next time) and no signature image (it asks the server).
            Assert.False((await station.Api.GetAcceptanceStatusAsync(memberId: created.Id)).Single(s => s.Code == DocumentCodes.MemberTerms).AcceptedCurrent);
            await using (var db = station.Api.Store.CreateContext())
            {
                var row = await db.DocumentAcceptances.AsNoTracking().SingleAsync(a => a.Id == accepted.Id);
                Assert.Equal((true, (byte[]?)null), (row.HasSignature, row.Signature));
            }

            Assert.Equal(png, await station.Api.GetAcceptanceSignatureAsync(accepted.Id));
            var compared = await Compare.AssertSameAsync(fx, station);
            var server = await Compare.ServerAsync(fx, ModelScope.Reception);
            foreach (var table in new[] { "document_templates", "document_template_versions", "document_acceptances" })
            {
                Assert.NotEmpty(server.Single(t => t.Table == table).Rows);
            }

            output.WriteLine($"Offline: a new member's terms with a signature, a privacy acceptance, a staff acknowledgement; {compared} reception rows identical.");
        }
        finally
        {
            station.Offline = false;
            await station.DisposeAsync();
            station.DeleteFiles();
        }
    }
}
