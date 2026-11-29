using TwinCourse.Contracts;
using TwinCourse.Monolith.Modules.Enrollment.Internal;

namespace TwinCourse.Monolith.Tests;

public sealed class EnrollmentStateTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 9, 0, 0, TimeSpan.Zero);

    private static Enrollment NewEnrollment() => Enrollment.Start(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 100, Now);

    [Fact]
    public void A_new_enrollment_is_pending()
    {
        Assert.Equal(EnrollmentStatus.Pending, NewEnrollment().Status);
    }

    [Fact]
    public void A_pending_enrollment_can_be_confirmed()
    {
        var enrollment = NewEnrollment();

        enrollment.Confirm(Now.AddSeconds(1));

        Assert.Equal(EnrollmentStatus.Confirmed, enrollment.Status);
        Assert.Equal(Now.AddSeconds(1), enrollment.UpdatedAt);
    }

    [Fact]
    public void A_pending_enrollment_can_be_rejected_with_a_reason()
    {
        var enrollment = NewEnrollment();

        enrollment.Reject(RejectReason.CourseFull, Now);

        Assert.Equal((EnrollmentStatus.Rejected, (RejectReason?)RejectReason.CourseFull), (enrollment.Status, enrollment.RejectReason));
    }

    [Fact]
    public void A_finished_enrollment_cannot_change_again()
    {
        var confirmed = NewEnrollment();
        confirmed.Confirm(Now);
        var rejected = NewEnrollment();
        rejected.Reject(RejectReason.InsufficientCredits, Now);

        Assert.Throws<InvalidOperationException>(() => confirmed.Reject(RejectReason.CourseFull, Now));
        Assert.Throws<InvalidOperationException>(() => rejected.Confirm(Now));
    }
}
