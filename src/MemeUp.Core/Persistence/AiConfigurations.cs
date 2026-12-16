using MemeUp.AI;
using MemeUp.Core.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class AiUsageConfiguration : IEntityTypeConfiguration<AiUsageEntry>
{
    public void Configure(EntityTypeBuilder<AiUsageEntry> b)
    {
        b.ToTable("AiUsage");
        b.Property(u => u.Feature).HasConversion<string>().HasMaxLength(32);
        b.Property(u => u.Model).HasMaxLength(200);
        b.Property(u => u.PromptVersion).HasMaxLength(120);
        b.Property(u => u.CostUsd).HasPrecision(12, 6);
        b.HasIndex(u => new { u.Feature, u.OccurredAt });
        b.HasIndex(u => u.OccurredAt);
    }
}
