using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public static class Api
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<CourseResponse> CreateCourseAsync(this HttpClient client, int priceCredits = 100, int capacity = 30, string? title = null)
    {
        var response = await client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest(title ?? $"Course {Guid.NewGuid():N}", priceCredits, capacity), Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<CourseResponse>(Json, Ct))!;
    }

    public static async Task<CouponResponse> CreateCouponAsync(this HttpClient client, Guid courseId, string code, int percentOff)
    {
        var response = await client.PostAsJsonAsync($"/api/courses/{courseId}/coupons", new CreateCouponRequest(code, percentOff), Json, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<CouponResponse>(Json, Ct))!;
    }

    public static async Task<CourseResponse> GetCourseAsync(this HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<CourseResponse>($"/api/courses/{id}", Json, Ct))!;

    public static async Task<WalletResponse> TopUpAsync(this HttpClient client, Guid studentId, long amount)
    {
        var response = await client.PostAsJsonAsync($"/api/students/{studentId}/wallet/top-ups", new TopUpRequest(amount), Json, Ct);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<WalletResponse>(Json, Ct))!;
    }

    public static async Task<WalletResponse> GetWalletAsync(this HttpClient client, Guid studentId) =>
        (await client.GetFromJsonAsync<WalletResponse>($"/api/students/{studentId}/wallet", Json, Ct))!;

    public static async Task<EnrollmentResponse> EnrollAsync(this HttpClient client, Guid studentId, Guid courseId, string? couponCode = null)
    {
        var response = await client.PostEnrollmentAsync(studentId, courseId, couponCode);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        return (await response.Content.ReadFromJsonAsync<EnrollmentResponse>(Json, Ct))!;
    }

    public static async Task<HttpResponseMessage> PostEnrollmentAsync(this HttpClient client, Guid studentId, Guid courseId, string? couponCode = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var response = await client.PostAsJsonAsync("/api/enrollments", new EnrollRequest(studentId, courseId, couponCode), Json, Ct);
            if (response.StatusCode != HttpStatusCode.NotFound || DateTime.UtcNow > deadline)
            {
                return response;
            }

            await Task.Delay(50, Ct);
        }
    }

    public static async Task<EnrollmentResponse> GetEnrollmentAsync(this HttpClient client, Guid id) =>
        (await client.GetFromJsonAsync<EnrollmentResponse>($"/api/enrollments/{id}", Json, Ct))!;

    public static async Task<EnrollmentResponse> WaitUntilFinalAsync(this HttpClient client, Guid enrollmentId)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));

        while (true)
        {
            var enrollment = (await client.GetFromJsonAsync<EnrollmentResponse>($"/api/enrollments/{enrollmentId}", Json, timeout.Token))!;
            if (enrollment.Status != EnrollmentStatus.Pending)
            {
                return enrollment;
            }

            await Task.Delay(50, timeout.Token);
        }
    }

    public static async Task<EnrollmentResponse> EnrollAndWaitAsync(this HttpClient client, Guid studentId, Guid courseId, string? couponCode = null)
    {
        var accepted = await client.EnrollAsync(studentId, courseId, couponCode);

        return await client.WaitUntilFinalAsync(accepted.Id);
    }

    public static async Task<Guid> StudentWithCreditsAsync(this HttpClient client, long credits)
    {
        var studentId = Guid.NewGuid();
        await client.TopUpAsync(studentId, credits);

        return studentId;
    }

    public static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        return await response.Content.ReadFromJsonAsync<JsonElement>(Json, Ct);
    }
}
