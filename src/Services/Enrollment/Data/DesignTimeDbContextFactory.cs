using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TwinCourse.Enrollment.Data;

public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<EnrollmentDbContext>
{
    public EnrollmentDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<EnrollmentDbContext>()
            .UseNpgsql("Host=localhost;Database=enrollment")
            .UseSnakeCaseNamingConvention()
            .Options);
}
