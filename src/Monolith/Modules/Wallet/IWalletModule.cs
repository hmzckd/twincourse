namespace TwinCourse.Monolith.Modules.Wallet;

public interface IWalletModule
{
    Task<bool> TryPayForEnrollmentAsync(Guid studentId, long amount, Guid enrollmentId, CancellationToken ct);
}
