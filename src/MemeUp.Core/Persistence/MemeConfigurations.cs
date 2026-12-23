using System.Text.Json;
using MemeUp.AI.Structured;
using MemeUp.Core.Memes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MemeUp.Core.Persistence;

internal sealed class MemeConfiguration : IEntityTypeConfiguration<Meme>
{
    public void Configure(EntityTypeBuilder<Meme> b)
    {
        b.Property(m => m.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(m => m.SourceUrl).HasMaxLength(2048);
        b.Property(m => m.Attribution).HasMaxLength(500);
        b.Property(m => m.ImageUrl).HasMaxLength(1024);
        b.Property(m => m.OriginalImageUrl).HasMaxLength(1024);
        b.Property(m => m.FallbackImageUrl).HasMaxLength(1024);
        b.Ignore(m => m.DisplayImageUrl);
        b.Ignore(m => m.StoredImages);
        b.Property(m => m.Transcript).HasMaxLength(4000);
        b.Property(m => m.Scene).HasMaxLength(4000);
        b.Property(m => m.Version).IsRowVersion();
        b.Property(m => m.Flags).HasColumnType("text[]");
        b.Property(m => m.ReviewNote).HasMaxLength(1000);
        b.HasOne<Content.Level>().WithMany().HasForeignKey(m => m.LevelId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(m => new { m.Status, m.CreatedAt });

        // The Meme Card is a document produced and replaced as a whole, so it is stored as one jsonb value
        // in the same shape the model returned it (camelCase, as validated).
        b.Property(m => m.Card)
            .HasColumnType("jsonb")
            .HasConversion(
                card => card == null ? null : JsonSerializer.Serialize(card, StructuredOutput.JsonOptions),
                json => json == null ? null : JsonSerializer.Deserialize<MemeCard>(json, StructuredOutput.JsonOptions),
                new ValueComparer<MemeCard?>(
                    (a, b) => JsonSerializer.Serialize(a, StructuredOutput.JsonOptions) == JsonSerializer.Serialize(b, StructuredOutput.JsonOptions),
                    c => JsonSerializer.Serialize(c, StructuredOutput.JsonOptions).GetHashCode(StringComparison.Ordinal),
                    c => c));

        b.Property(m => m.CriticNotes)
            .HasColumnType("jsonb")
            .HasConversion(
                notes => notes == null ? null : JsonSerializer.Serialize(notes, StructuredOutput.JsonOptions),
                json => json == null ? null : JsonSerializer.Deserialize<List<CriticProblem>>(json, StructuredOutput.JsonOptions),
                new ValueComparer<IReadOnlyList<CriticProblem>?>(
                    (a, b) => JsonSerializer.Serialize(a, StructuredOutput.JsonOptions) == JsonSerializer.Serialize(b, StructuredOutput.JsonOptions),
                    n => JsonSerializer.Serialize(n, StructuredOutput.JsonOptions).GetHashCode(StringComparison.Ordinal),
                    n => n));

        b.Property(m => m.DraftTasks)
            .HasColumnType("jsonb")
            .HasConversion(
                tasks => tasks == null ? null : JsonSerializer.Serialize(tasks, StructuredOutput.JsonOptions),
                json => json == null ? null : JsonSerializer.Deserialize<List<GeneratedTask>>(json, StructuredOutput.JsonOptions),
                new ValueComparer<IReadOnlyList<GeneratedTask>?>(
                    (a, b) => JsonSerializer.Serialize(a, StructuredOutput.JsonOptions) == JsonSerializer.Serialize(b, StructuredOutput.JsonOptions),
                    t => JsonSerializer.Serialize(t, StructuredOutput.JsonOptions).GetHashCode(StringComparison.Ordinal),
                    t => t));
    }
}

internal sealed class TakedownRequestConfiguration : IEntityTypeConfiguration<TakedownRequest>
{
    public void Configure(EntityTypeBuilder<TakedownRequest> b)
    {
        b.Property(r => r.Reason).HasConversion<string>().HasMaxLength(32);
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(r => r.Message).HasMaxLength(TakedownRequest.MaxMessageLength);
        b.Property(r => r.Contact).HasMaxLength(TakedownRequest.MaxContactLength);
        b.Property(r => r.ResolutionNote).HasMaxLength(1000);
        b.HasOne<Meme>().WithMany().HasForeignKey(r => r.MemeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(r => new { r.Status, r.CreatedAt });
    }
}

internal sealed class MemeEditConfiguration : IEntityTypeConfiguration<MemeEdit>
{
    public void Configure(EntityTypeBuilder<MemeEdit> b)
    {
        b.Property(e => e.BeforeJson).HasColumnType("jsonb");
        b.Property(e => e.AfterJson).HasColumnType("jsonb");
        b.HasOne<Meme>().WithMany().HasForeignKey(e => e.MemeId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(e => e.EditedAt);
    }
}

internal sealed class PipelineRunConfiguration : IEntityTypeConfiguration<PipelineRun>
{
    public void Configure(EntityTypeBuilder<PipelineRun> b)
    {
        b.Property(r => r.Status).HasConversion<string>().HasMaxLength(32);
        b.Property(r => r.Error).HasMaxLength(2000);
        b.HasOne<Meme>().WithMany().HasForeignKey(r => r.MemeId).OnDelete(DeleteBehavior.Cascade);

        // The work queue: workers claim the oldest queued run.
        b.HasIndex(r => new { r.Status, r.CreatedAt });
        b.HasIndex(r => r.MemeId);

        b.OwnsMany(r => r.Steps, s =>
        {
            s.ToJson();
            s.Property(x => x.Status).HasConversion<string>();
        });
    }
}
