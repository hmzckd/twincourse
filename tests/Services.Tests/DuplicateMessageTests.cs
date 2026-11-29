using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog;
using TwinCourse.Catalog.Data;
using TwinCourse.Contracts;
using TwinCourse.Enrollment;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;
using TwinCourse.Wallet;
using TwinCourse.Wallet.Data;
using Wolverine;

namespace TwinCourse.Services.Tests;

public sealed class DuplicateMessageTests(ServicesApp app)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_repeated_ReserveSeat_takes_one_seat_and_gives_the_same_answer_twice()
    {
        var course = await CreateCourseAsync(capacity: 3);
        var reserve = new ReserveSeat(Guid.CreateVersion7(), course.Id);

        var first = await CatalogAsync((db, bus) => ReserveSeatHandler.Handle(reserve, db, bus, TimeProvider.System, Ct));
        var second = await CatalogAsync((db, bus) => ReserveSeatHandler.Handle(reserve, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new SeatReserved(reserve.EnrollmentId)], first);
        Assert.Equal(first, second);
        Assert.Equal(2, await SeatsLeftAsync(course.Id));
    }

    [Fact]
    public async Task A_repeated_ReleaseSeat_gives_the_seat_back_only_once()
    {
        var course = await CreateCourseAsync(capacity: 3);
        var kept = new ReserveSeat(Guid.CreateVersion7(), course.Id);
        var released = new ReserveSeat(Guid.CreateVersion7(), course.Id);
        await CatalogAsync((db, bus) => ReserveSeatHandler.Handle(kept, db, bus, TimeProvider.System, Ct));
        await CatalogAsync((db, bus) => ReserveSeatHandler.Handle(released, db, bus, TimeProvider.System, Ct));

        var release = new ReleaseSeat(released.EnrollmentId);
        await CatalogAsync((db, _) => ReleaseSeatHandler.Handle(release, db, TimeProvider.System, Ct));
        await CatalogAsync((db, _) => ReleaseSeatHandler.Handle(release, db, TimeProvider.System, Ct));

        Assert.Equal(2, await SeatsLeftAsync(course.Id));
    }

    [Fact]
    public async Task Two_copies_of_DebitCredits_at_the_same_time_charge_once()
    {
        var studentId = Guid.CreateVersion7();
        await TopUpAsync(studentId, 100);
        var debit = new DebitCredits(Guid.CreateVersion7(), studentId, 60);

        var replies = await Task.WhenAll(
            WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct)),
            WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct)));

        Assert.All(replies, reply => Assert.Equal([new CreditsDebited(debit.EnrollmentId)], reply));
        var wallet = await GetWalletAsync(studentId);
        Assert.Equal(40, wallet.Balance);
        Assert.Single(wallet.Transactions, t => t.EnrollmentId == debit.EnrollmentId);
    }

    [Fact]
    public async Task A_repeated_DebitCredits_keeps_its_first_answer_even_after_a_top_up()
    {
        var studentId = Guid.CreateVersion7();
        await TopUpAsync(studentId, 50);
        var debit = new DebitCredits(Guid.CreateVersion7(), studentId, 60);

        var first = await WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct));
        await TopUpAsync(studentId, 100);
        var second = await WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new DebitRejected(debit.EnrollmentId)], first);
        Assert.Equal(first, second);
        Assert.Equal(150, (await GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task A_repeated_DebitRejected_asks_for_the_seat_back_only_once()
    {
        var enrollmentId = await SeedPendingEnrollmentAsync();
        var rejected = new DebitRejected(enrollmentId);

        var first = await EnrollmentAsync((db, bus) => DebitRejectedHandler.Handle(rejected, db, bus, TimeProvider.System, Ct));
        var second = await EnrollmentAsync((db, bus) => DebitRejectedHandler.Handle(rejected, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new ReleaseSeat(enrollmentId)], first);
        Assert.Empty(second);
        var enrollment = (await app.Gateway.GetFromJsonAsync<EnrollmentResponse>($"/api/enrollments/{enrollmentId}", Ct))!;
        Assert.Equal((EnrollmentStatus.Rejected, (RejectReason?)RejectReason.InsufficientCredits), (enrollment.Status, enrollment.RejectReason));
    }

    [Fact]
    public async Task A_repeated_CreditsDebited_announces_the_enrollment_only_once()
    {
        var enrollmentId = await SeedPendingEnrollmentAsync();
        var debited = new CreditsDebited(enrollmentId);

        var first = await EnrollmentAsync((db, bus) => CreditsDebitedHandler.Handle(debited, db, bus, TimeProvider.System, Ct));
        var second = await EnrollmentAsync((db, bus) => CreditsDebitedHandler.Handle(debited, db, bus, TimeProvider.System, Ct));

        var confirmed = Assert.IsType<EnrollmentConfirmed>(Assert.Single(first));
        Assert.Equal(enrollmentId, confirmed.EnrollmentId);
        Assert.Empty(second);
    }

    private Task<IReadOnlyList<object>> CatalogAsync(Func<CatalogDbContext, IMessageContext, Task> handle) =>
        HandleAsync("catalog", handle);

    private Task<IReadOnlyList<object>> WalletAsync(Func<WalletDbContext, IMessageContext, Task> handle) =>
        HandleAsync("wallet", handle);

    private Task<IReadOnlyList<object>> EnrollmentAsync(Func<EnrollmentDbContext, IMessageContext, Task> handle) =>
        HandleAsync("enrollment", handle);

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

    private async Task<Guid> SeedPendingEnrollmentAsync()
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

    private async Task<CourseResponse> CreateCourseAsync(int capacity)
    {
        var response = await app.Gateway.PostAsJsonAsync("/api/courses", new CreateCourseRequest("Duplicate messages", 10, capacity), Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CourseResponse>(Ct))!;
    }

    private async Task<int> SeatsLeftAsync(Guid courseId) =>
        (await app.Gateway.GetFromJsonAsync<CourseResponse>($"/api/courses/{courseId}", Ct))!.SeatsLeft;

    private async Task TopUpAsync(Guid studentId, long amount) =>
        (await app.Gateway.PostAsJsonAsync($"/api/students/{studentId}/wallet/top-ups", new TopUpRequest(amount), Ct)).EnsureSuccessStatusCode();

    private async Task<WalletResponse> GetWalletAsync(Guid studentId) =>
        (await app.Gateway.GetFromJsonAsync<WalletResponse>($"/api/students/{studentId}/wallet", Ct))!;
}
