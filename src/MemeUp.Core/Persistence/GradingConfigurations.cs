using MemeUp.Core.Grading;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class GradeCacheEntryConfiguration : IEntityTypeConfiguration<GradeCacheEntry>
{
    public void Configure(EntityTypeBuilder<GradeCacheEntry> b)
    {
        b.ToTable("GradeCache");
        b.HasKey(e => e.Key);
        b.Property(e => e.Key).HasMaxLength(64);
        b.Property(e => e.Feedback).HasMaxLength(GradeVerdict.MaxFeedbackLength + 100);
        b.Property(e => e.Correction).HasMaxLength(AnswerGrader.MaxAnswerLength * 2 + 100);
        b.Property(e => e.PromptVersion).HasMaxLength(128);

        // A deleted Task takes its cached grades with it.
        b.HasOne<Content.TaskItem>().WithMany().HasForeignKey(e => e.TaskId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(e => e.TaskId);
    }
}
