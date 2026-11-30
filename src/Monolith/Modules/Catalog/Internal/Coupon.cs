namespace TwinCourse.Monolith.Modules.Catalog.Internal;

internal sealed class Coupon
{
    public Guid CourseId { get; init; }
    public required string Code { get; init; }
    public int PercentOff { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
