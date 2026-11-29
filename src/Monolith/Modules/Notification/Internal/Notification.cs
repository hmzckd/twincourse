namespace TwinCourse.Monolith.Modules.Notification.Internal;

internal sealed class Notification
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public Guid EnrollmentId { get; init; }
    public required string Message { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
