namespace Gym.Infrastructure.Persistence;

// Documents and contracts (H3, docs/PLAN.md "Documents and contracts (H3)").
public sealed partial class GymDbContext
{
    /// <summary>Synced to the Reception PCs.</summary>
    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();

    /// <summary>Synced to the Reception PCs.</summary>
    public DbSet<DocumentTemplateVersion> DocumentTemplateVersions => Set<DocumentTemplateVersion>();

    /// <summary>Synced to the Reception PCs (without the signature image).</summary>
    public DbSet<DocumentAcceptance> DocumentAcceptances => Set<DocumentAcceptance>();

    /// <summary>Server only.</summary>
    public DbSet<StaffContract> StaffContracts => Set<StaffContract>();
}
