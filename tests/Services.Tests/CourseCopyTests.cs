using System.Net;
using System.Net.Http.Json;
using Npgsql;
using TwinCourse.Contracts;

namespace TwinCourse.Services.Tests;

public sealed class CourseCopyTests(ServicesApp app)
{
    [Fact]
    public async Task A_new_course_reaches_the_enrollment_service_copy_through_rabbitmq()
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await app.Gateway.PostAsJsonAsync("/api/courses", new CreateCourseRequest("Event-driven design", 150, 20), ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var course = (await response.Content.ReadFromJsonAsync<CourseResponse>(ct))!;

        await using var enrollmentDb = await app.OpenDatabaseAsync("enrollment");
        var copy = await WaitForCopyAsync(enrollmentDb, course.Id);

        Assert.Equal(("Event-driven design", 150), copy);
    }

    private static async Task<(string Title, int PriceCredits)> WaitForCopyAsync(NpgsqlConnection db, Guid courseId)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            await using var command = new NpgsqlCommand("SELECT title, price_credits FROM enrollment.courses WHERE id = @id", db);
            command.Parameters.AddWithValue("id", courseId);
            await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            if (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                return (reader.GetString(0), reader.GetInt32(1));
            }

            Assert.True(DateTime.UtcNow < deadline, $"Course {courseId} never reached the enrollment service.");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }
}
