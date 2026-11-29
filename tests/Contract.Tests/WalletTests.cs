using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class WalletTests
{
    private readonly TwinCourseApp app;

    public WalletTests(TwinCourseApp app)
    {
        this.app = app;
        app.Requires(Feature.Wallet);
    }

    [Fact]
    public async Task A_new_student_has_an_empty_wallet()
    {
        var studentId = Guid.NewGuid();

        var wallet = await app.Client.GetWalletAsync(studentId);

        Assert.Equal(studentId, wallet.StudentId);
        Assert.Equal(0, wallet.Balance);
        Assert.Empty(wallet.Transactions);
    }

    [Fact]
    public async Task Top_ups_add_to_the_balance_and_are_listed_newest_first()
    {
        var studentId = Guid.NewGuid();

        await app.Client.TopUpAsync(studentId, 300);
        var afterSecond = await app.Client.TopUpAsync(studentId, 200);

        Assert.Equal(500, afterSecond.Balance);
        Assert.Equal([200L, 300L], afterSecond.Transactions.Select(t => t.Amount));
        Assert.All(afterSecond.Transactions, t => Assert.Equal(WalletTransactionKind.TopUp, t.Kind));
        var read = await app.Client.GetWalletAsync(studentId);
        Assert.Equal(afterSecond.Balance, read.Balance);
        Assert.Equal(afterSecond.Transactions, read.Transactions);
    }

    [Fact]
    public async Task Parallel_top_ups_for_the_same_student_are_not_lost()
    {
        var studentId = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => app.Client.TopUpAsync(studentId, 10)));

        var wallet = await app.Client.GetWalletAsync(studentId);
        Assert.Equal(200, wallet.Balance);
        Assert.Equal(20, wallet.Transactions.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_001)]
    public async Task An_invalid_top_up_returns_400(long amount)
    {
        var response = await app.Client.PostAsJsonAsync(
            $"/api/students/{Guid.NewGuid()}/wallet/top-ups", new TopUpRequest(amount), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        Assert.True(problem.GetProperty("errors").TryGetProperty("amount", out _));
    }
}
