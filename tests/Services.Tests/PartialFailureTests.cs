using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Services.Tests;

[CollectionDefinition(nameof(PartialFailureTests), DisableParallelization = true)]
public sealed class PartialFailureCollection;

[Collection(nameof(PartialFailureTests))]
public sealed class PartialFailureTests(ServicesApp app)
{
    private static CancellationToken Ct => SagaSteps.Ct;

    private readonly SagaSteps steps = new(app);

    [Fact]
    public async Task While_the_wallet_is_down_an_enrollment_waits_and_it_completes_when_the_wallet_is_back()
    {
        var course = await steps.CreateCourseAsync(capacity: 5);
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 100);
        await WaitUntilEnrollmentKnowsAsync(course.Id);

        var (accepted, whileDown, seatsWhileDown, topUpWhileDown) = await WhileDownAsync("wallet", async () =>
        {
            var accepted = await EnrollAsync(studentId, course.Id);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            return (accepted,
                await steps.GetEnrollmentAsync(accepted.Id),
                await steps.SeatsLeftAsync(course.Id),
                await StatusAsync(ct => app.Gateway.PostAsJsonAsync($"/api/students/{studentId}/wallet/top-ups", new TopUpRequest(10), ct)));
        });

        Assert.Equal(EnrollmentStatus.Pending, whileDown.Status);
        Assert.Equal(4, seatsWhileDown);
        AssertUnavailable(topUpWhileDown);
        Assert.Equal(EnrollmentStatus.Confirmed, (await WaitUntilFinalAsync(accepted.Id)).Status);
        Assert.Equal(90, (await steps.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task While_the_catalog_is_down_courses_cannot_be_listed_but_enrollments_are_accepted_and_complete_later()
    {
        var course = await steps.CreateCourseAsync(capacity: 5);
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 100);
        await WaitUntilEnrollmentKnowsAsync(course.Id);

        var (listWhileDown, accepted, whileDown, walletWhileDown) = await WhileDownAsync("catalog", async () =>
        {
            var list = await StatusAsync(ct => app.Gateway.GetAsync("/api/courses", ct));
            var accepted = await EnrollAsync(studentId, course.Id);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            return (list, accepted, await steps.GetEnrollmentAsync(accepted.Id), await steps.GetWalletAsync(studentId));
        });

        AssertUnavailable(listWhileDown);
        Assert.Equal(EnrollmentStatus.Pending, whileDown.Status);
        Assert.Equal(100, walletWhileDown.Balance);
        Assert.Equal(EnrollmentStatus.Confirmed, (await WaitUntilFinalAsync(accepted.Id)).Status);
        Assert.Equal(4, await steps.SeatsLeftAsync(course.Id));
    }

    [Fact]
    public async Task While_the_notification_service_is_down_enrollments_are_confirmed_and_the_notification_arrives_later()
    {
        var course = await steps.CreateCourseAsync(capacity: 5);
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 100);
        await WaitUntilEnrollmentKnowsAsync(course.Id);

        var (confirmed, notificationsWhileDown) = await WhileDownAsync("notification", async () =>
        {
            var accepted = await EnrollAsync(studentId, course.Id);
            return (await WaitUntilFinalAsync(accepted.Id),
                await StatusAsync(ct => app.Gateway.GetAsync($"/api/students/{studentId}/notifications", ct)));
        });

        Assert.Equal(EnrollmentStatus.Confirmed, confirmed.Status);
        AssertUnavailable(notificationsWhileDown);
        await WaitForNotificationAsync(studentId);
    }

    [Fact]
    public async Task While_the_enrollment_service_is_down_nobody_can_enroll_but_courses_and_wallets_still_work()
    {
        var course = await steps.CreateCourseAsync(capacity: 5);
        var studentId = Guid.CreateVersion7();
        await WaitUntilEnrollmentKnowsAsync(course.Id);

        var (enrollWhileDown, listWhileDown, topUpWhileDown) = await WhileDownAsync("enrollment", async () => (
            await StatusAsync(ct => app.Gateway.PostAsJsonAsync("/api/enrollments", new EnrollRequest(studentId, course.Id), ct)),
            await StatusAsync(ct => app.Gateway.GetAsync("/api/courses", ct)),
            await StatusAsync(ct => app.Gateway.PostAsJsonAsync($"/api/students/{studentId}/wallet/top-ups", new TopUpRequest(50), ct))));

        AssertUnavailable(enrollWhileDown);
        Assert.Equal(HttpStatusCode.OK, listWhileDown);
        Assert.Equal(HttpStatusCode.OK, topUpWhileDown);
    }

    [Fact]
    public async Task While_rabbitmq_is_down_enrollments_are_accepted_and_the_outbox_sends_them_when_it_is_back()
    {
        var course = await steps.CreateCourseAsync(capacity: 5);
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 100);
        await WaitUntilEnrollmentKnowsAsync(course.Id);

        var (accepted, whileDown, seatsWhileDown) = await WhileDownAsync("rabbitmq", async () =>
        {
            var accepted = await EnrollAsync(studentId, course.Id);
            await Task.Delay(TimeSpan.FromSeconds(3), Ct);
            return (accepted, await steps.GetEnrollmentAsync(accepted.Id), await steps.SeatsLeftAsync(course.Id));
        });

        Assert.Equal(EnrollmentStatus.Pending, whileDown.Status);
        Assert.Equal(5, seatsWhileDown);
        Assert.Equal(EnrollmentStatus.Confirmed, (await WaitUntilFinalAsync(accepted.Id)).Status);
    }

    private async Task<T> WhileDownAsync<T>(string service, Func<Task<T>> observe)
    {
        await app.StopAsync(service);
        try
        {
            return await observe();
        }
        finally
        {
            await app.StartAsync(service);
        }
    }

    private static async Task<HttpStatusCode?> StatusAsync(Func<CancellationToken, Task<HttpResponseMessage>> send)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            return (await send(timeout.Token)).StatusCode;
        }
        catch (OperationCanceledException) when (!Ct.IsCancellationRequested)
        {
            return null;
        }
    }

    private static void AssertUnavailable(HttpStatusCode? status) =>
        Assert.True(status is null || (int)status >= 500, $"Expected no answer or a 5xx, got {status}.");

    private async Task<EnrollmentResponse> EnrollAsync(Guid studentId, Guid courseId)
    {
        var response = await app.Gateway.PostAsJsonAsync("/api/enrollments", new EnrollRequest(studentId, courseId), Ct);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<EnrollmentResponse>(Ct))!;
    }

    private async Task WaitUntilEnrollmentKnowsAsync(Guid courseId)
    {
        await using var db = await app.OpenDatabaseAsync("enrollment");
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            await using var command = new Npgsql.NpgsqlCommand("SELECT count(*) FROM enrollment.courses WHERE id = @id", db);
            command.Parameters.AddWithValue("id", courseId);
            if ((long)(await command.ExecuteScalarAsync(Ct))! == 1)
            {
                return;
            }

            Assert.True(DateTime.UtcNow < deadline, "The course never reached the enrollment service.");
            await Task.Delay(50, Ct);
        }
    }

    private async Task<EnrollmentResponse> WaitUntilFinalAsync(Guid enrollmentId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var enrollment = await steps.GetEnrollmentAsync(enrollmentId);
            if (enrollment.Status != EnrollmentStatus.Pending || DateTime.UtcNow > deadline)
            {
                return enrollment;
            }

            await Task.Delay(100, Ct);
        }
    }

    private async Task WaitForNotificationAsync(Guid studentId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var response = await app.Gateway.GetAsync($"/api/students/{studentId}/notifications", Ct);
            if (response.StatusCode == HttpStatusCode.OK
                && (await response.Content.ReadFromJsonAsync<List<NotificationResponse>>(Ct))!.Count == 1)
            {
                return;
            }

            Assert.True(DateTime.UtcNow < deadline, "The notification never arrived.");
            await Task.Delay(100, Ct);
        }
    }
}
