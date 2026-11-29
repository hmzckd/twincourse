using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class NotificationTests
{
    private readonly TwinCourseApp app;

    public NotificationTests(TwinCourseApp app)
    {
        this.app = app;
        app.Requires(Feature.Notifications);
    }

    [Fact]
    public async Task A_confirmed_enrollment_sends_one_notification_and_a_rejected_one_sends_none()
    {
        app.Requires(Feature.Rejections);
        var expensive = await app.Client.CreateCourseAsync(priceCredits: 500, capacity: 5);
        var affordable = await app.Client.CreateCourseAsync(priceCredits: 70, capacity: 5, title: "Distributed Systems");
        var studentId = await app.Client.StudentWithCreditsAsync(100);

        var rejected = await app.Client.EnrollAndWaitAsync(studentId, expensive.Id);
        var confirmed = await app.Client.EnrollAndWaitAsync(studentId, affordable.Id);
        Assert.Equal(EnrollmentStatus.Rejected, rejected.Status);
        Assert.Equal(EnrollmentStatus.Confirmed, confirmed.Status);

        await Eventually.Equal(1, async () => (await GetNotificationsAsync(studentId)).Count);
        var notification = Assert.Single(await GetNotificationsAsync(studentId));
        Assert.Equal(confirmed.Id, notification.EnrollmentId);
        Assert.Contains("Distributed Systems", notification.Message);
    }

    [Fact]
    public async Task A_confirmed_enrollment_sends_a_notification_with_the_course_title()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 70, capacity: 5, title: "Event Sourcing");
        var studentId = await app.Client.StudentWithCreditsAsync(70);

        var confirmed = await app.Client.EnrollAndWaitAsync(studentId, course.Id);

        Assert.Equal(EnrollmentStatus.Confirmed, confirmed.Status);
        await Eventually.Equal(1, async () => (await GetNotificationsAsync(studentId)).Count);
        var notification = Assert.Single(await GetNotificationsAsync(studentId));
        Assert.Equal(confirmed.Id, notification.EnrollmentId);
        Assert.Contains("Event Sourcing", notification.Message);
    }

    [Fact]
    public async Task A_student_without_enrollments_has_no_notifications()
    {
        Assert.Empty(await GetNotificationsAsync(Guid.NewGuid()));
    }

    private async Task<List<NotificationResponse>> GetNotificationsAsync(Guid studentId) =>
        (await app.Client.GetFromJsonAsync<List<NotificationResponse>>($"/api/students/{studentId}/notifications", Api.Json, Api.Ct))!;
}
