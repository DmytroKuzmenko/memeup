using MemeUp.Core.Accounts;
using MemeUp.Core.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> b)
    {
        b.ToTable("Accounts");
        b.Property(a => a.DisplayName).HasMaxLength(64);

        // Guests have no email, so Identity's RequireUniqueEmail cannot be used; the database enforces it instead.
        b.HasIndex(a => a.NormalizedEmail).IsUnique().HasFilter("\"NormalizedEmail\" IS NOT NULL").HasDatabaseName("UX_Accounts_NormalizedEmail");
    }
}

internal sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<RefreshToken>
{
    public void Configure(EntityTypeBuilder<RefreshToken> b)
    {
        b.Property(t => t.TokenHash).HasMaxLength(64);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasIndex(t => t.FamilyId);
        b.Property(t => t.Version).IsRowVersion();
        b.HasOne<Account>().WithMany().HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Progress belongs to an Account; deleting the Account deletes it (right to erasure).</summary>
internal sealed class LearnerOwnershipConfiguration :
    IEntityTypeConfiguration<LevelProgress>,
    IEntityTypeConfiguration<TaskProgress>,
    IEntityTypeConfiguration<TaskAttempt>,
    IEntityTypeConfiguration<AttemptLog>
{
    public void Configure(EntityTypeBuilder<LevelProgress> b) =>
        b.HasOne<Account>().WithMany().HasForeignKey(p => p.LearnerId).OnDelete(DeleteBehavior.Cascade);

    public void Configure(EntityTypeBuilder<TaskProgress> b) =>
        b.HasOne<Account>().WithMany().HasForeignKey(p => p.LearnerId).OnDelete(DeleteBehavior.Cascade);

    public void Configure(EntityTypeBuilder<TaskAttempt> b) =>
        b.HasOne<Account>().WithMany().HasForeignKey(p => p.LearnerId).OnDelete(DeleteBehavior.Cascade);

    public void Configure(EntityTypeBuilder<AttemptLog> b) =>
        b.HasOne<Account>().WithMany().HasForeignKey(p => p.LearnerId).OnDelete(DeleteBehavior.Cascade);
}
