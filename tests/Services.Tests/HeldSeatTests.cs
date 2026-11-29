using TwinCourse.Catalog;
using TwinCourse.Messaging;

namespace TwinCourse.Services.Tests;

public sealed class HeldSeatTests(ServicesApp app)
{
    private static CancellationToken Ct => SagaSteps.Ct;

    private readonly SagaSteps steps = new(app);

    [Fact]
    public async Task A_seat_held_for_a_payment_that_later_fails_turns_others_away_until_it_is_released()
    {
        var course = await steps.CreateCourseAsync(capacity: 1);
        var cannotPay = new ReserveSeat(Guid.CreateVersion7(), course.Id);
        var canPay = new ReserveSeat(Guid.CreateVersion7(), course.Id);

        await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(cannotPay, db, bus, TimeProvider.System, Ct));
        var turnedAway = await steps.CatalogAsync((db, bus) => ReserveSeatHandler.Handle(canPay, db, bus, TimeProvider.System, Ct));
        await steps.CatalogAsync((db, _) => ReleaseSeatHandler.Handle(new ReleaseSeat(cannotPay.EnrollmentId), db, TimeProvider.System, Ct));

        Assert.Equal([new SeatRejected(canPay.EnrollmentId)], turnedAway);
        Assert.Equal(1, await steps.SeatsLeftAsync(course.Id));
    }
}
