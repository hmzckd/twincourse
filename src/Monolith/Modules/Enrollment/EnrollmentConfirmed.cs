namespace TwinCourse.Monolith.Modules.Enrollment;

public sealed record EnrollmentConfirmed(
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string CourseTitle,
    int PriceCredits,
    DateTimeOffset ConfirmedAt);
