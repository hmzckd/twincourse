using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class EnrollmentTests
{
    private readonly TwinCourseApp app;

    public EnrollmentTests(TwinCourseApp app)
    {
        this.app = app;
        app.Requires(Feature.Enrollment);
    }

    [Fact]
    public async Task Enrolling_takes_a_seat_and_charges_the_price()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 120, capacity: 5);
        var studentId = await app.Client.StudentWithCreditsAsync(200);

        var response = await app.Client.PostEnrollmentAsync(studentId, course.Id);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var accepted = await response.Content.ReadFromJsonAsync<EnrollmentResponse>(Api.Json, Api.Ct);
        Assert.Equal($"/api/enrollments/{accepted!.Id}", response.Headers.Location?.OriginalString);

        var enrollment = await app.Client.WaitUntilFinalAsync(accepted.Id);
        Assert.Equal(EnrollmentStatus.Confirmed, enrollment.Status);
        Assert.Null(enrollment.RejectReason);
        Assert.Equal(120, enrollment.PriceCredits);
        Assert.Equal(4, (await app.Client.GetCourseAsync(course.Id)).SeatsLeft);

        var wallet = await app.Client.GetWalletAsync(studentId);
        Assert.Equal(80, wallet.Balance);
        var payment = wallet.Transactions[0];
        Assert.Equal((-120L, WalletTransactionKind.Enrollment, (Guid?)enrollment.Id), (payment.Amount, payment.Kind, payment.EnrollmentId));
    }

    [Fact]
    public async Task Not_enough_credits_rejects_the_enrollment_and_gives_the_seat_back()
    {
        app.Requires(Feature.Rejections);
        var course = await app.Client.CreateCourseAsync(priceCredits: 100, capacity: 5);
        var studentId = await app.Client.StudentWithCreditsAsync(60);

        var enrollment = await app.Client.EnrollAndWaitAsync(studentId, course.Id);

        Assert.Equal((EnrollmentStatus.Rejected, (RejectReason?)RejectReason.InsufficientCredits), (enrollment.Status, enrollment.RejectReason));
        await Eventually.Equal(5, async () => (await app.Client.GetCourseAsync(course.Id)).SeatsLeft);
        Assert.Equal(60, (await app.Client.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task A_full_course_rejects_the_enrollment_without_charging()
    {
        app.Requires(Feature.Rejections);
        var course = await app.Client.CreateCourseAsync(priceCredits: 50, capacity: 1);
        var first = await app.Client.StudentWithCreditsAsync(50);
        var second = await app.Client.StudentWithCreditsAsync(50);

        Assert.Equal(EnrollmentStatus.Confirmed, (await app.Client.EnrollAndWaitAsync(first, course.Id)).Status);
        var rejected = await app.Client.EnrollAndWaitAsync(second, course.Id);

        Assert.Equal((EnrollmentStatus.Rejected, (RejectReason?)RejectReason.CourseFull), (rejected.Status, rejected.RejectReason));
        Assert.Equal(50, (await app.Client.GetWalletAsync(second)).Balance);
    }

    [Fact]
    public async Task A_student_cannot_hold_two_active_enrollments_in_the_same_course()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 10, capacity: 5);
        var studentId = await app.Client.StudentWithCreditsAsync(100);
        await app.Client.EnrollAndWaitAsync(studentId, course.Id);

        var response = await app.Client.PostEnrollmentAsync(studentId, course.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AlreadyEnrolled, (await response.ReadProblemAsync()).GetProperty("code").GetString());
        Assert.Equal(90, (await app.Client.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task A_rejected_student_can_try_again_after_topping_up()
    {
        app.Requires(Feature.Rejections);
        var course = await app.Client.CreateCourseAsync(priceCredits: 100, capacity: 5);
        var studentId = await app.Client.StudentWithCreditsAsync(40);
        Assert.Equal(EnrollmentStatus.Rejected, (await app.Client.EnrollAndWaitAsync(studentId, course.Id)).Status);

        await app.Client.TopUpAsync(studentId, 60);
        var second = await app.Client.EnrollAndWaitAsync(studentId, course.Id);

        Assert.Equal(EnrollmentStatus.Confirmed, second.Status);
        Assert.Equal(0, (await app.Client.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task Enrolling_in_an_unknown_course_returns_404()
    {
        var response = await app.Client.PostAsJsonAsync("/api/enrollments", new EnrollRequest(Guid.NewGuid(), Guid.NewGuid()), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.CourseNotFound, (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_unknown_enrollment_returns_404()
    {
        var response = await app.Client.GetAsync($"/api/enrollments/{Guid.NewGuid()}", Api.Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.EnrollmentNotFound, (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_enrollment_without_ids_returns_400()
    {
        var response = await app.Client.PostAsJsonAsync("/api/enrollments", new EnrollRequest(Guid.Empty, Guid.Empty), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadProblemAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty("studentId", out _));
        Assert.True(errors.TryGetProperty("courseId", out _));
    }
}
