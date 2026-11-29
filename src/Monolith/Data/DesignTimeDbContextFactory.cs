using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TwinCourse.Monolith.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<MonolithDbContext>
{
    public MonolithDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<MonolithDbContext>()
            .UseNpgsql("Host=localhost;Database=twincourse")
            .UseSnakeCaseNamingConvention()
            .Options;

        return new MonolithDbContext(options);
    }
}
