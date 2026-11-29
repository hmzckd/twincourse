using Microsoft.EntityFrameworkCore;

namespace TwinCourse.Monolith.Data;

public sealed class MonolithDbContext(DbContextOptions<MonolithDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MonolithDbContext).Assembly);
    }
}
