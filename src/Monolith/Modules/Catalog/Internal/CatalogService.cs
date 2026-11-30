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

    public Task<int?> FindCouponPercentOffAsync(Guid courseId, string code, CancellationToken ct) =>
        db.Set<Coupon>()
            .Where(c => c.CourseId == courseId && c.Code == code)
            .Select(c => (int?)c.PercentOff)
            .SingleOrDefaultAsync(ct);

    public async Task<bool> TryTakeSeatAsync(Guid courseId, CancellationToken ct) =>
        await db.Set<Course>()
            .Where(c => c.Id == courseId && c.SeatsTaken < c.Capacity)
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.SeatsTaken, c => c.SeatsTaken + 1), ct) == 1;
}
