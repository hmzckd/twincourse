using System.Text;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using TwinCourse.Messaging;
using TwinCourse.Wallet.Data;

namespace TwinCourse.Services.Tests;

public sealed class DeadLetterTests(ServicesApp app)
{
    [Fact]
    public async Task A_message_that_keeps_failing_is_tried_three_times_then_moved_to_the_dead_letter_queue()
    {
        var poison = new DebitCredits(Guid.CreateVersion7(), Guid.CreateVersion7(), Amount: 0);

        await app.Bus.SendAsync(poison);
        var deadLetter = await app.TakeDeadLetterAsync(m => Encoding.UTF8.GetString(m.Body.Span).Contains(poison.EnrollmentId.ToString()));

        Assert.NotNull(deadLetter);
        Assert.Equal("3", Header(deadLetter, "attempts"));
        Assert.Equal(typeof(InvalidOperationException).FullName, Header(deadLetter, "exception-type"));
        Assert.Equal("rabbitmq://queue/wallet", Header(deadLetter, "original-destination"));

        await using var wallet = await app.CreateDbContextAsync<WalletDbContext>("wallet");
        Assert.False(await wallet.Payments.AnyAsync(p => p.EnrollmentId == poison.EnrollmentId, TestContext.Current.CancellationToken));
    }

    private static string? Header(BasicGetResult message, string name) =>
        message.BasicProperties.Headers is { } headers && headers.TryGetValue(name, out var value) && value is byte[] bytes
            ? Encoding.UTF8.GetString(bytes)
            : null;
}
