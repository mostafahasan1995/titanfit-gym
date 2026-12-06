using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// Documents and contracts (H3, docs/PLAN.md "Documents and contracts (H3)"). Synced to the Reception PCs (row version):
// the templates, their versions and the acceptances. Server only: the staff contracts. The H3 settings columns are
// configured here too (EF applies every configuration of an entity).

internal sealed class DocumentTemplateConfiguration : IEntityTypeConfiguration<DocumentTemplate>
{
    public void Configure(EntityTypeBuilder<DocumentTemplate> b)
    {
        b.ToTable("document_templates");
        b.HasRowVersion();
        b.HasKey(t => t.Id);
        b.Property(t => t.Code).HasMaxLength(DocumentTemplate.CodeMaxLength);
        b.Property(t => t.Audience).HasConversion<string>().HasMaxLength(16);
        b.Property(t => t.NameEn).HasMaxLength(DocumentTemplate.NameMaxLength);
        b.Property(t => t.NameAr).HasMaxLength(DocumentTemplate.NameMaxLength);
        b.HasIndex(t => t.Code).IsUnique().HasDatabaseName("ux_document_templates_code");
    }
}

internal sealed class DocumentTemplateVersionConfiguration : IEntityTypeConfiguration<DocumentTemplateVersion>
{
    public void Configure(EntityTypeBuilder<DocumentTemplateVersion> b)
    {
        b.ToTable("document_template_versions", t => t.HasCheckConstraint("ck_document_template_versions_number", "number >= 1"));
        b.HasRowVersion();
        b.HasKey(v => v.Id);
        b.Property(v => v.Note).HasMaxLength(DocumentTemplateVersion.NoteMaxLength);
        b.HasOne<DocumentTemplate>().WithMany().HasForeignKey(v => v.TemplateId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(v => v.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => new { v.TemplateId, v.Number }).IsUnique().HasDatabaseName("ux_document_template_versions_number");
    }
}

internal sealed class DocumentAcceptanceConfiguration : IEntityTypeConfiguration<DocumentAcceptance>
{
    public void Configure(EntityTypeBuilder<DocumentAcceptance> b)
    {
        b.ToTable("document_acceptances", t => t.HasCheckConstraint("ck_document_acceptances_subject", "(member_id IS NULL) <> (staff_id IS NULL)"));
        b.HasRowVersion();
        b.HasKey(a => a.Id);
        b.Property(a => a.Id).ValueGeneratedNever();
        b.Property(a => a.Language).HasConversion<string>().HasMaxLength(8);
        b.Property(a => a.Context).HasConversion<string>().HasMaxLength(16);
        b.Property(a => a.Station).HasMaxLength(DocumentAcceptance.StationMaxLength);
        b.Property(a => a.Note).HasMaxLength(DocumentAcceptance.NoteMaxLength);
        b.HasOne<DocumentTemplate>().WithMany().HasForeignKey(a => a.TemplateId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DocumentTemplateVersion>().WithMany().HasForeignKey(a => a.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Member>().WithMany().HasForeignKey(a => a.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(a => a.RecordedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => new { a.MemberId, a.TemplateId });
        b.HasIndex(a => new { a.StaffId, a.TemplateId });
        b.HasIndex(a => a.AcceptedAt);
    }
}

internal sealed class StaffContractConfiguration : IEntityTypeConfiguration<StaffContract>
{
    public void Configure(EntityTypeBuilder<StaffContract> b)
    {
        b.ToTable("staff_contracts", t =>
        {
            t.HasCheckConstraint("ck_staff_contracts_months", "months >= 1");
            t.HasCheckConstraint("ck_staff_contracts_probation", "probation_months >= 0");
            t.HasCheckConstraint("ck_staff_contracts_dates", "end_date >= start_date");
        });
        b.HasKey(c => c.Id);
        b.Ignore(c => c.IsSigned);
        b.Property(c => c.Language).HasConversion<string>().HasMaxLength(8);
        b.Property(c => c.SignMethod).HasConversion<string>().HasMaxLength(16);
        b.Property(c => c.Note).HasMaxLength(StaffContract.NoteMaxLength);
        b.Property(c => c.TerminationNote).HasMaxLength(StaffContract.NoteMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DocumentTemplate>().WithMany().HasForeignKey(c => c.TemplateId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<DocumentTemplateVersion>().WithMany().HasForeignKey(c => c.TemplateVersionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffContract>().WithMany().HasForeignKey(c => c.PreviousContractId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.SignedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.TerminatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(c => c.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(c => c.StaffId);
        b.HasIndex(c => c.EndDate);
        b.HasIndex(c => c.PreviousContractId);
    }
}

/// <summary>The H3 settings: the gym's details on the documents and the contracts' notice days (default 30).</summary>
internal sealed class SettingsH3Configuration : IEntityTypeConfiguration<GymSettings>
{
    public void Configure(EntityTypeBuilder<GymSettings> b)
    {
        b.Property(s => s.LegalName).HasMaxLength(GymSettings.LegalNameMaxLength);
        b.Property(s => s.Address).HasMaxLength(GymSettings.AddressMaxLength);
        b.Property(s => s.Phone).HasMaxLength(GymSettings.PhoneMaxLength);
        b.Property(s => s.ManagerName).HasMaxLength(GymSettings.ManagerNameMaxLength);
        b.Property(s => s.RegistrationNo).HasMaxLength(GymSettings.RegistrationNoMaxLength);
        b.Property(s => s.ContractNoticeDays).HasDefaultValue(ContractRules.DefaultNoticeDays).HasSentinel(-1);
    }
}
