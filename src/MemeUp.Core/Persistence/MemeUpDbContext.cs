using MemeUp.Core.Accounts;
using MemeUp.Core.Ai;
using MemeUp.Core.Content;
using MemeUp.Core.Memes;
using MemeUp.Core.Progress;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Core.Persistence;

public sealed class MemeUpDbContext(DbContextOptions<MemeUpDbContext> options)
    : IdentityDbContext<Account, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Theme> Themes => Set<Theme>();
    public DbSet<Level> Levels => Set<Level>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<LevelProgress> LevelProgress => Set<LevelProgress>();
    public DbSet<TaskProgress> TaskProgress => Set<TaskProgress>();
    public DbSet<TaskAttempt> TaskAttempts => Set<TaskAttempt>();
    public DbSet<AttemptLog> AttemptLogs => Set<AttemptLog>();
    public DbSet<AiUsageEntry> AiUsage => Set<AiUsageEntry>();
    public DbSet<Meme> Memes => Set<Meme>();
    public DbSet<PipelineRun> PipelineRuns => Set<PipelineRun>();
    public DbSet<MemeEdit> MemeEdits => Set<MemeEdit>();
    public DbSet<TakedownRequest> TakedownRequests => Set<TakedownRequest>();
    public DbSet<Grading.GradeCacheEntry> GradeCache => Set<Grading.GradeCacheEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(MemeUpDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        ArgumentNullException.ThrowIfNull(configurationBuilder);

        // Readable enum values in the database; safe to reorder enum members.
        configurationBuilder.Properties<PublishStatus>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<TaskType>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<LevelStatus>().HaveConversion<string>().HaveMaxLength(32);
        configurationBuilder.Properties<AttemptOutcome>().HaveConversion<string>().HaveMaxLength(32);
    }
}
