using Microsoft.EntityFrameworkCore;
using TwinCourse.Monolith.Data;

namespace TwinCourse.Monolith.Modules.Catalog.Internal;

internal sealed class CatalogService(MonolithDbContext db) : ICatalogModule
{
    public Task<CourseInfo?> FindCourseAsync(Guid courseId, CancellationToken ct) =>
        db.Set<Course>()
            .AsNoTracking()
            .Where(c => c.Id == courseId)
            .Select(c => new CourseInfo(c.Id, c.Title, c.PriceCredits))
            .SingleOrDefaultAsync(ct);

    public async Task<bool> TryTakeSeatAsync(Guid courseId, CancellationToken ct) =>
        await db.Set<Course>()
            .Where(c => c.Id == courseId && c.SeatsTaken < c.Capacity)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.SeatsTaken, c => c.SeatsTaken + 1), ct) == 1;
}
