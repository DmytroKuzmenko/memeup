using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace MemeUp.Core.Persistence;

/// <summary>Used by <c>dotnet ef</c> only. Migrations never need a live database to be generated.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MemeUpDbContext>
{
    public MemeUpDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<MemeUpDbContext>()
            .UseNpgsql("Host=localhost;Database=memeup")
            .Options);
}
