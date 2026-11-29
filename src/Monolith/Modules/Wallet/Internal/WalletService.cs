using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;

namespace TwinCourse.Monolith.Modules.Wallet.Internal;

internal sealed class WalletService(MonolithDbContext db, TimeProvider clock) : IWalletModule
{
    public async Task<bool> TryPayForEnrollmentAsync(Guid studentId, long amount, Guid enrollmentId, CancellationToken ct)
    {
        var debited = await db.Set<WalletAccount>()
            .Where(a => a.StudentId == studentId && a.Balance >= amount)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.Balance, a => a.Balance - amount), ct);

        if (debited == 0)
        {
            return false;
        }

        var now = clock.GetUtcNow();
        db.Set<WalletTransaction>().Add(new WalletTransaction
        {
            Id = Guid.CreateVersion7(now),
            StudentId = studentId,
            Amount = -amount,
            Kind = WalletTransactionKind.Enrollment,
            EnrollmentId = enrollmentId,
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);
        return true;
    }
}
