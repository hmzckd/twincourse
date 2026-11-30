namespace TwinCourse.Monolith.Modules.Catalog;

public interface ICatalogModule
{
    Task<CourseInfo?> FindCourseAsync(Guid courseId, CancellationToken ct);

    Task<int?> FindCouponPercentOffAsync(Guid courseId, string code, CancellationToken ct);

    Task<bool> TryTakeSeatAsync(Guid courseId, CancellationToken ct);
}

public sealed record CourseInfo(Guid Id, string Title, int PriceCredits);
