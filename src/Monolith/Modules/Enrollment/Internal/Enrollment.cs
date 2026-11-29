using TwinCourse.Contracts;

namespace TwinCourse.Monolith.Modules.Enrollment.Internal;

internal sealed class Enrollment
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public Guid CourseId { get; init; }
    public int PriceCredits { get; init; }
    public EnrollmentStatus Status { get; private set; }
    public RejectReason? RejectReason { get; private set; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static Enrollment Start(Guid id, Guid studentId, Guid courseId, int priceCredits, DateTimeOffset now) =>
        new()
        {
            Id = id,
            StudentId = studentId,
            CourseId = courseId,
            PriceCredits = priceCredits,
            Status = EnrollmentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

    public void Confirm(DateTimeOffset now)
    {
        EnsurePending();
        Status = EnrollmentStatus.Confirmed;
        UpdatedAt = now;
    }

    public void Reject(RejectReason reason, DateTimeOffset now)
    {
        EnsurePending();
        Status = EnrollmentStatus.Rejected;
        RejectReason = reason;
        UpdatedAt = now;
    }

    public EnrollmentResponse ToResponse() =>
        new(Id, StudentId, CourseId, PriceCredits, Status, RejectReason, CreatedAt);

    private void EnsurePending()
    {
        if (Status != EnrollmentStatus.Pending)
        {
            throw new InvalidOperationException($"Enrollment {Id} is already {Status}.");
        }
    }
}
