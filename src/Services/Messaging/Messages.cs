namespace TwinCourse.Messaging;

public sealed record CourseCreated(Guid CourseId, string Title, int PriceCredits);

public sealed record CouponCreated(Guid CourseId, string Code, int PercentOff);

public sealed record ReserveSeat(Guid EnrollmentId, Guid CourseId);

public sealed record SeatReserved(Guid EnrollmentId);

public sealed record SeatRejected(Guid EnrollmentId);

public sealed record ReleaseSeat(Guid EnrollmentId);

public sealed record DebitCredits(Guid EnrollmentId, Guid StudentId, long Amount);

public sealed record CreditsDebited(Guid EnrollmentId);

public sealed record DebitRejected(Guid EnrollmentId);

public sealed record EnrollmentConfirmed(
    Guid EnrollmentId,
    Guid StudentId,
    Guid CourseId,
    string CourseTitle,
    int PriceCredits,
    DateTimeOffset ConfirmedAt);
