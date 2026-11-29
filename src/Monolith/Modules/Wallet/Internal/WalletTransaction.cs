using TwinCourse.Contracts;

namespace TwinCourse.Monolith.Modules.Wallet.Internal;

internal sealed class WalletTransaction
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public long Amount { get; init; }
    public WalletTransactionKind Kind { get; init; }
    public Guid? EnrollmentId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}
