using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class ConcurrencyTests
{
    private readonly TwinCourseApp app;

    public ConcurrencyTests(TwinCourseApp app)
    {
        this.app = app;
        app.Requires(Feature.Rejections);
    }

    [Fact]
    public async Task Fifty_students_racing_for_ten_seats_fill_exactly_ten()
    {
        const int seats = 10;
        const int students = 50;
        const int price = 100;
        var course = await app.Client.CreateCourseAsync(priceCredits: price, capacity: seats);
        var studentIds = await Task.WhenAll(Enumerable.Range(0, students).Select(_ => app.Client.StudentWithCreditsAsync(price)));

        var accepted = await Task.WhenAll(studentIds.Select(id => app.Client.EnrollAsync(id, course.Id)));
        var results = await Task.WhenAll(accepted.Select(e => app.Client.WaitUntilFinalAsync(e.Id)));

        Assert.Equal(seats, results.Count(e => e.Status == EnrollmentStatus.Confirmed));
        Assert.Equal(students - seats, results.Count(e => e.RejectReason == RejectReason.CourseFull));
        await Eventually.Equal(0, async () => (await app.Client.GetCourseAsync(course.Id)).SeatsLeft);

        var balances = await Task.WhenAll(studentIds.Select(id => app.Client.GetWalletAsync(id)));
        Assert.Equal((long)(students - seats) * price, balances.Sum(w => w.Balance));
    }
}
