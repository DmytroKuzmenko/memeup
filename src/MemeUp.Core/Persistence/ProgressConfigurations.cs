using MemeUp.Core.Content;
using MemeUp.Core.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class LevelProgressConfiguration : IEntityTypeConfiguration<LevelProgress>
{
    public void Configure(EntityTypeBuilder<LevelProgress> b)
    {
        b.HasIndex(p => new { p.LearnerId, p.LevelId }).IsUnique();
        b.Property(p => p.Version).IsRowVersion();
        b.HasOne<Level>().WithMany().HasForeignKey(p => p.LevelId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TaskProgressConfiguration : IEntityTypeConfiguration<TaskProgress>
{
    public void Configure(EntityTypeBuilder<TaskProgress> b)
    {
        b.HasIndex(p => new { p.LearnerId, p.TaskId }).IsUnique();
        b.HasIndex(p => new { p.LearnerId, p.LevelId });
        b.Property(p => p.Version).IsRowVersion();
        b.HasOne<TaskItem>().WithMany().HasForeignKey(p => p.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class TaskAttemptConfiguration : IEntityTypeConfiguration<TaskAttempt>
{
    public void Configure(EntityTypeBuilder<TaskAttempt> b)
    {
        b.HasIndex(a => a.Token).IsUnique();
        b.HasIndex(a => new { a.LearnerId, a.TaskId, a.IsFinalized });
        b.Property(a => a.Version).IsRowVersion();
        b.HasOne<TaskItem>().WithMany().HasForeignKey(a => a.TaskId).OnDelete(DeleteBehavior.Cascade);
    }
}

/// <summary>Attempt logs keep no foreign keys to content: history survives content deletion.</summary>
internal sealed class AttemptLogConfiguration : IEntityTypeConfiguration<AttemptLog>
{
    public void Configure(EntityTypeBuilder<AttemptLog> b)
    {
        b.HasIndex(l => new { l.LearnerId, l.SubmittedAt });
        b.Property(l => l.ClientAgent).HasMaxLength(512);
        b.Property(l => l.ClientTimeZone).HasMaxLength(64);
    }
}
