using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog.Data;
using TwinCourse.Contracts;
using TwinCourse.Enrollment.Data;
using TwinCourse.Wallet.Data;
using Wolverine;

namespace TwinCourse.Services.Tests;

public sealed class SagaSteps(ServicesApp app)
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public Task<IReadOnlyList<object>> CatalogAsync(Func<CatalogDbContext, IMessageContext, Task> handle) =>
        HandleAsync("catalog", handle);

    public Task<IReadOnlyList<object>> WalletAsync(Func<WalletDbContext, IMessageContext, Task> handle) =>
        HandleAsync("wallet", handle);

    public Task<IReadOnlyList<object>> EnrollmentAsync(Func<EnrollmentDbContext, IMessageContext, Task> handle) =>
        HandleAsync("enrollment", handle);

    public async Task<Guid> SeedPendingEnrollmentAsync()
    {
        await using var db = await app.CreateDbContextAsync<EnrollmentDbContext>("enrollment");
        var now = DateTimeOffset.UtcNow;
        var course = new CourseCopy { Id = Guid.CreateVersion7(), Title = "Seeded course", PriceCredits = 30 };
        var enrollment = new Enrollment.Data.Enrollment
        {
            Id = Guid.CreateVersion7(),
            StudentId = Guid.CreateVersion7(),
            CourseId = course.Id,
            PriceCredits = course.PriceCredits,
            Status = EnrollmentStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Courses.Add(course);
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync(Ct);

        return enrollment.Id;
    }

    public async Task<CourseResponse> CreateCourseAsync(int capacity)
    {
        var response = await app.Gateway.PostAsJsonAsync("/api/courses", new CreateCourseRequest("Saga steps", 10, capacity), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CourseResponse>(Ct))!;
    }

    public async Task<int> SeatsLeftAsync(Guid courseId) =>
        (await app.Gateway.GetFromJsonAsync<CourseResponse>($"/api/courses/{courseId}", Ct))!.SeatsLeft;

    public async Task TopUpAsync(Guid studentId, long amount) =>
        (await app.Gateway.PostAsJsonAsync($"/api/students/{studentId}/wallet/top-ups", new TopUpRequest(amount), Ct)).EnsureSuccessStatusCode();

    public async Task<WalletResponse> GetWalletAsync(Guid studentId) =>
        (await app.Gateway.GetFromJsonAsync<WalletResponse>($"/api/students/{studentId}/wallet", Ct))!;

    public async Task<EnrollmentResponse> GetEnrollmentAsync(Guid enrollmentId) =>
        (await app.Gateway.GetFromJsonAsync<EnrollmentResponse>($"/api/enrollments/{enrollmentId}", Ct))!;

    private async Task<IReadOnlyList<object>> HandleAsync<TContext>(string service, Func<TContext, IMessageContext, Task> handle)
        where TContext : DbContext
    {
        await using var db = await app.CreateDbContextAsync<TContext>(service);
        var bus = new TestMessageContext();

        await using var transaction = await db.Database.BeginTransactionAsync(Ct);
        await handle(db, bus);
        await db.SaveChangesAsync(Ct);
        await transaction.CommitAsync(Ct);

        return bus.Published.Cast<Envelope>().Select(envelope => envelope.Message!).ToList();
    }
}
