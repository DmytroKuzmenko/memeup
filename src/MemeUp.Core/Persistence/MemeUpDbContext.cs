using MemeUp.Core.Content;
using MemeUp.Core.Progress;
using Microsoft.EntityFrameworkCore;

namespace MemeUp.Core.Persistence;

public sealed class MemeUpDbContext(DbContextOptions<MemeUpDbContext> options) : DbContext(options)
{
    public DbSet<Theme> Themes => Set<Theme>();
    public DbSet<Level> Levels => Set<Level>();
    public DbSet<TaskItem> Tasks => Set<TaskItem>();
    public DbSet<LevelProgress> LevelProgress => Set<LevelProgress>();
    public DbSet<TaskProgress> TaskProgress => Set<TaskProgress>();
    public DbSet<TaskAttempt> TaskAttempts => Set<TaskAttempt>();
    public DbSet<AttemptLog> AttemptLogs => Set<AttemptLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MemeUpDbContext).Assembly);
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
