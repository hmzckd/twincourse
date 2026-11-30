using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog;
using TwinCourse.Contracts;
using TwinCourse.Enrollment;
using TwinCourse.Enrollment.Data;
using TwinCourse.Messaging;
using TwinCourse.Wallet;

namespace TwinCourse.Services.Tests;

public sealed class DuplicateMessageTests(ServicesApp app)
{
    private static CancellationToken Ct => SagaSteps.Ct;

    private readonly SagaSteps steps = new(app);

    [Fact]
    public async Task A_repeated_ReserveSeat_takes_one_seat_and_gives_the_same_answer_twice()
    {
        var course = await steps.CreateCourseAsync(capacity: 3);
        var reserve = new ReserveSeat(Guid.CreateVersion7(), course.Id);

        var first = await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(reserve, db, bus, TimeProvider.System, Ct));
        var second = await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(reserve, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new SeatReserved(reserve.EnrollmentId)], first);
        Assert.Equal(first, second);
        Assert.Equal(2, await steps.SeatsLeftAsync(course.Id));
    }

    [Fact]
    public async Task A_repeated_ReleaseSeat_gives_the_seat_back_only_once()
    {
        var course = await steps.CreateCourseAsync(capacity: 3);
        var kept = new ReserveSeat(Guid.CreateVersion7(), course.Id);
        var released = new ReserveSeat(Guid.CreateVersion7(), course.Id);
        await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(kept, db, bus, TimeProvider.System, Ct));
        await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(released, db, bus, TimeProvider.System, Ct));

        var release = new ReleaseSeat(released.EnrollmentId);
        await steps.CatalogAsync((db, _) => ReleaseSeatHandler.Handle(release, db, TimeProvider.System, Ct));
        await steps.CatalogAsync((db, _) => ReleaseSeatHandler.Handle(release, db, TimeProvider.System, Ct));

        Assert.Equal(2, await steps.SeatsLeftAsync(course.Id));
    }

    [Fact]
    public async Task Two_copies_of_DebitCredits_at_the_same_time_charge_once()
    {
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 100);
        var debit = new DebitCredits(Guid.CreateVersion7(), studentId, 60);

        var replies = await Task.WhenAll(
            steps.WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct)),
            steps.WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct)));

        Assert.All(replies, reply => Assert.Equal([new CreditsDebited(debit.EnrollmentId)], reply));
        var wallet = await steps.GetWalletAsync(studentId);
        Assert.Equal(40, wallet.Balance);
        Assert.Single(wallet.Transactions, t => t.EnrollmentId == debit.EnrollmentId);
    }

    [Fact]
    public async Task A_repeated_DebitCredits_keeps_its_first_answer_even_after_a_top_up()
    {
        var studentId = Guid.CreateVersion7();
        await steps.TopUpAsync(studentId, 50);
        var debit = new DebitCredits(Guid.CreateVersion7(), studentId, 60);

        var first = await steps.WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct));
        await steps.TopUpAsync(studentId, 100);
        var second = await steps.WalletAsync((db, bus) => DebitCreditsHandler.Handle(debit, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new DebitRejected(debit.EnrollmentId)], first);
        Assert.Equal(first, second);
        Assert.Equal(150, (await steps.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task A_repeated_DebitRejected_asks_for_the_seat_back_only_once()
    {
        var enrollmentId = await steps.SeedPendingEnrollmentAsync();
        var rejected = new DebitRejected(enrollmentId);

        var first = await steps.EnrollmentAsync((db, bus) => DebitRejectedHandler.Handle(rejected, db, bus, TimeProvider.System, Ct));
        var second = await steps.EnrollmentAsync((db, bus) => DebitRejectedHandler.Handle(rejected, db, bus, TimeProvider.System, Ct));

        Assert.Equal([new ReleaseSeat(enrollmentId)], first);
        Assert.Empty(second);
        var enrollment = await steps.GetEnrollmentAsync(enrollmentId);
        Assert.Equal((EnrollmentStatus.Rejected, (RejectReason?)RejectReason.InsufficientCredits), (enrollment.Status, enrollment.RejectReason));
    }

    [Fact]
    public async Task A_repeated_CreditsDebited_announces_the_enrollment_only_once()
    {
        var enrollmentId = await steps.SeedPendingEnrollmentAsync();
        var debited = new CreditsDebited(enrollmentId);

        var first = await steps.EnrollmentAsync((db, bus) => CreditsDebitedHandler.Handle(debited, db, bus, TimeProvider.System, Ct));
        var second = await steps.EnrollmentAsync((db, bus) => CreditsDebitedHandler.Handle(debited, db, bus, TimeProvider.System, Ct));

        var confirmed = Assert.IsType<EnrollmentConfirmed>(Assert.Single(first));
        Assert.Equal(enrollmentId, confirmed.EnrollmentId);
        Assert.Empty(second);
    }

    [Fact]
    public async Task A_repeated_CouponCreated_leaves_one_coupon_in_the_copy()
    {
        var created = new CouponCreated(Guid.CreateVersion7(), "TWICE10", 10);

        await steps.EnrollmentAsync((db, _) => CouponCreatedHandler.Handle(created, db, Ct));
        await steps.EnrollmentAsync((db, _) => CouponCreatedHandler.Handle(created, db, Ct));

        await using var db = await app.CreateDbContextAsync<EnrollmentDbContext>("enrollment");
        var copies = await db.Coupons.Where(c => c.CourseId == created.CourseId).ToListAsync(Ct);
        Assert.Equal(10, Assert.Single(copies).PercentOff);
    }
}
