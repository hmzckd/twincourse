namespace TwinCourse.Contracts;

public sealed record NotificationResponse(Guid Id, Guid EnrollmentId, string Message, DateTimeOffset CreatedAt);
