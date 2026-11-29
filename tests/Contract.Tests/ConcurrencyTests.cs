using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class ConcurrencyTests(TwinCourseApp app)
{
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

    [Fact]
    public async Task Racing_students_with_and_without_enough_credits_keep_seats_and_credits_adding_up()
    {
        const int seats = 3;
        const int price = 100;
        var course = await app.Client.CreateCourseAsync(priceCredits: price, capacity: seats);
        var canPay = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => app.Client.StudentWithCreditsAsync(price)));
        var cannotPay = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => app.Client.StudentWithCreditsAsync(price / 2)));
        var everyone = canPay.Concat(cannotPay).ToArray();

        var accepted = await Task.WhenAll(everyone.Select(id => app.Client.EnrollAsync(id, course.Id)));
        var results = await Task.WhenAll(accepted.Select(e => app.Client.WaitUntilFinalAsync(e.Id)));

        var confirmed = results.Where(e => e.Status == EnrollmentStatus.Confirmed).ToArray();
        Assert.InRange(confirmed.Length, 0, seats);
        Assert.All(confirmed, e => Assert.Contains(e.StudentId, canPay));
        Assert.All(results.Where(e => cannotPay.Contains(e.StudentId)), e => Assert.Equal(EnrollmentStatus.Rejected, e.Status));
        await Eventually.Equal(seats - confirmed.Length, async () => (await app.Client.GetCourseAsync(course.Id)).SeatsLeft);

        var balances = await Task.WhenAll(everyone.Select(id => app.Client.GetWalletAsync(id)));
        Assert.Equal(canPay.Length * price + cannotPay.Length * (price / 2) - confirmed.Length * price, balances.Sum(w => w.Balance));
    }
}
