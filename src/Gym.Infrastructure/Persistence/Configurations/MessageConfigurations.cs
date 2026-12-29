using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

// Messages to the members' phones (v0.9, docs/PLAN.md "Messages"). Server only, not synced.

internal sealed class SmsSettingsConfiguration : IEntityTypeConfiguration<SmsSettings>
{
    public void Configure(EntityTypeBuilder<SmsSettings> b)
    {
        b.ToTable("sms_settings", t => t.HasCheckConstraint("ck_sms_settings_single_row", $"id = {SmsSettings.SingletonId}"));
        b.HasKey(s => s.Id);
        b.Property(s => s.Id).ValueGeneratedNever();
        b.Property(s => s.UserName).HasMaxLength(SmsSettings.UserNameMaxLength);
        b.Property(s => s.Sender).HasMaxLength(SmsSettings.SenderMaxLength);
        b.Property(s => s.Way).HasConversion<string>().HasMaxLength(16);
        b.Property(s => s.CertificateFingerprint).HasMaxLength(64);
        b.Property(s => s.PauseError).HasConversion<string>().HasMaxLength(32);
        b.Property(s => s.PauseAnswer).HasMaxLength(SmsAnswers.MaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(s => s.CertificateAcceptedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(s => s.UpdatedById).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class SmsTemplateConfiguration : IEntityTypeConfiguration<SmsTemplate>
{
    public void Configure(EntityTypeBuilder<SmsTemplate> b)
    {
        b.ToTable("sms_templates");
        b.HasKey(t => t.Id);
        b.Property(t => t.Key).HasMaxLength(SmsTemplate.KeyMaxLength);
        b.Property(t => t.Name).HasMaxLength(SmsTemplate.NameMaxLength);
        b.Property(t => t.Code).HasMaxLength(SmsTemplate.CodeMaxLength);
        b.Property(t => t.Text).HasMaxLength(SmsText.MaxLength);
        b.Property(t => t.State).HasConversion<string>().HasMaxLength(16);
        b.Property(t => t.Notes).HasMaxLength(SmsTemplate.NotesMaxLength);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(t => t.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(t => t.Key).IsUnique().HasDatabaseName("ux_sms_templates_key");
    }
}

internal sealed class SmsRuleConfiguration : IEntityTypeConfiguration<SmsRule>
{
    public void Configure(EntityTypeBuilder<SmsRule> b)
    {
        b.ToTable("sms_rules");
        b.HasKey(r => r.Id);
        b.Property(r => r.Kind).HasConversion<string>().HasMaxLength(32);
        b.HasOne<SmsTemplate>().WithMany().HasForeignKey(r => r.TemplateId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(r => r.UpdatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => r.Kind).IsUnique().HasDatabaseName("ux_sms_rules_kind");
    }
}

internal sealed class SmsBatchConfiguration : IEntityTypeConfiguration<SmsBatch>
{
    public void Configure(EntityTypeBuilder<SmsBatch> b)
    {
        b.ToTable("sms_batches");
        b.HasKey(x => x.Id);
        b.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Audience).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Text).HasMaxLength(SmsText.MaxLength);
        b.HasOne<SmsTemplate>().WithMany().HasForeignKey(x => x.TemplateId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.RequestId).IsUnique().HasDatabaseName("ux_sms_batches_request");
    }
}

internal sealed class SmsMessageConfiguration : IEntityTypeConfiguration<SmsMessage>
{
    public void Configure(EntityTypeBuilder<SmsMessage> b)
    {
        b.ToTable("sms_messages");
        b.HasKey(m => m.Id);
        b.Property(m => m.MemberName).HasMaxLength(SmsMessage.NameMaxLength);
        b.Property(m => m.Number).HasMaxLength(SmsMessage.NumberMaxLength);
        b.Property(m => m.Kind).HasConversion<string>().HasMaxLength(32);
        b.Property(m => m.TemplateName).HasMaxLength(SmsTemplate.NameMaxLength);
        b.Property(m => m.TemplateCode).HasMaxLength(SmsTemplate.CodeMaxLength);
        b.Property(m => m.State).HasConversion<string>().HasMaxLength(16);
        b.Property(m => m.DedupeKey).HasMaxLength(SmsMessage.DedupeKeyMaxLength);
        b.Property(m => m.JobId).HasMaxLength(SmsMessage.JobIdMaxLength);
        b.Property(m => m.Error).HasConversion<string>().HasMaxLength(32);
        b.HasOne<SmsBatch>().WithMany().HasForeignKey(m => m.BatchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Member>().WithMany().HasForeignKey(m => m.MemberId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<SmsTemplate>().WithMany().HasForeignKey(m => m.TemplateId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<StaffMember>().WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);

        // Never the same reminder twice for a membership, whatever the program does.
        b.HasIndex(m => m.DedupeKey).IsUnique().HasDatabaseName("ux_sms_messages_dedupe_key");
        b.HasIndex(m => new { m.State, m.NotBefore });
        b.HasIndex(m => m.CreatedAt);
        b.HasIndex(m => m.ResentOfId);
    }
}
