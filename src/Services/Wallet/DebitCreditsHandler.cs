using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Messaging;
using TwinCourse.Wallet.Data;
using Wolverine;

namespace TwinCourse.Wallet;

public static class DebitCreditsHandler
{
    public static async Task Handle(DebitCredits message, WalletDbContext db, IMessageContext bus, TimeProvider clock, CancellationToken ct)
    {
        if (message.Amount <= 0)
        {
            throw new InvalidOperationException($"Enrollment {message.EnrollmentId} asked for a debit of {message.Amount}; a debit must be positive.");
        }

        var now = clock.GetUtcNow();
        var claimed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO wallet.payments (enrollment_id, student_id, amount, status, created_at)
            VALUES ({message.EnrollmentId}, {message.StudentId}, {message.Amount}, {nameof(PaymentStatus.Paid)}, {now})
            ON CONFLICT (enrollment_id) DO NOTHING
            """, ct);

        if (claimed == 0)
        {
            var earlier = await db.Payments.AsNoTracking().SingleAsync(p => p.EnrollmentId == message.EnrollmentId, ct);
            await ReplyAsync(bus, message.EnrollmentId, earlier.Status);
            return;
        }

        var debited = await db.Accounts
            .Where(a => a.StudentId == message.StudentId && a.Balance >= message.Amount)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Balance, a => a.Balance - message.Amount), ct) == 1;

        if (debited)
        {
            db.Transactions.Add(new WalletTransaction
            {
                Id = Guid.CreateVersion7(now),
                StudentId = message.StudentId,
                Amount = -message.Amount,
                Kind = WalletTransactionKind.Enrollment,
                EnrollmentId = message.EnrollmentId,
                CreatedAt = now
            });
        }
        else
        {
            await db.Payments
                .Where(p => p.EnrollmentId == message.EnrollmentId)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.Status, PaymentStatus.Rejected), ct);
        }

        await ReplyAsync(bus, message.EnrollmentId, debited ? PaymentStatus.Paid : PaymentStatus.Rejected);
    }

    private static ValueTask ReplyAsync(IMessageContext bus, Guid enrollmentId, PaymentStatus status) =>
        status == PaymentStatus.Paid
            ? bus.PublishAsync(new CreditsDebited(enrollmentId))
            : bus.PublishAsync(new DebitRejected(enrollmentId));
}
