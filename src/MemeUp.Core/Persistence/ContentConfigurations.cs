using MemeUp.Core.Content;
using MemeUp.Core.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class ThemeConfiguration : IEntityTypeConfiguration<Theme>
{
    public void Configure(EntityTypeBuilder<Theme> b)
    {
        b.Property(t => t.Name).HasMaxLength(200);
        b.Property(t => t.ImageUrl).HasMaxLength(1024);
        b.HasMany(t => t.Levels).WithOne(l => l.Theme).HasForeignKey(l => l.ThemeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(t => new { t.Status, t.OrderIndex });
        b.Property(t => t.Version).IsRowVersion();
    }
}

internal sealed class LevelConfiguration : IEntityTypeConfiguration<Level>
{
    public void Configure(EntityTypeBuilder<Level> b)
    {
        b.Property(l => l.Name).HasMaxLength(200);
        b.Property(l => l.ImageUrl).HasMaxLength(1024);
        b.Property(l => l.HeaderText).HasMaxLength(2000);
        b.HasMany(l => l.Tasks).WithOne(t => t.Level).HasForeignKey(t => t.LevelId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(l => new { l.ThemeId, l.Status, l.OrderIndex });
        b.Property(l => l.Version).IsRowVersion();
    }
}

internal sealed class TaskItemConfiguration : IEntityTypeConfiguration<TaskItem>
{
    public void Configure(EntityTypeBuilder<TaskItem> b)
    {
        b.ToTable("Tasks");
        b.Property(t => t.HeaderText).HasMaxLength(2000);
        b.Property(t => t.ImageUrl).HasMaxLength(1024);
        b.Property(t => t.ImageSourceUrl).HasMaxLength(1024);
        b.Property(t => t.ExplanationText).HasMaxLength(4000);
        b.Property(t => t.Rubric).HasMaxLength(TaskValidator.MaxRubricLength);
        b.Property(t => t.ReferenceAnswer).HasMaxLength(TaskValidator.MaxReferenceAnswerLength);
        b.Property(t => t.ExplanationTranslations)
            .HasColumnType("jsonb")
            .HasConversion(
                d => d == null ? null : System.Text.Json.JsonSerializer.Serialize(d, (System.Text.Json.JsonSerializerOptions?)null),
                json => json == null ? null : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json, (System.Text.Json.JsonSerializerOptions?)null),
                new Microsoft.EntityFrameworkCore.ChangeTracking.ValueComparer<Dictionary<string, string>?>(
                    (a, c) => a == null ? c == null : c != null && a.Count == c.Count && !a.Except(c).Any(),
                    d => d == null ? 0 : d.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key, kv.Value)),
                    d => d == null ? null : new Dictionary<string, string>(d)));
        b.HasIndex(t => new { t.LevelId, t.Status, t.OrderIndex });
        b.HasOne<Memes.Meme>().WithMany().HasForeignKey(t => t.MemeId).OnDelete(DeleteBehavior.SetNull);
        b.Property(t => t.Version).IsRowVersion();

        // Options only exist as part of their Task, so they live in a jsonb column next to it.
        b.OwnsMany(t => t.Options, o =>
        {
            o.ToJson();
            o.Property(x => x.Label).HasMaxLength(1024);
            o.Property(x => x.CorrectAnswer).HasMaxLength(1024);
        });
    }
}
