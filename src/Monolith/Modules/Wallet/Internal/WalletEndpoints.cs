using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;

namespace TwinCourse.Monolith.Modules.Wallet.Internal;

internal static class WalletEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var wallet = app.MapGroup("/api/students/{studentId:guid}/wallet");

        wallet.MapPost("/top-ups", TopUp);
        wallet.MapGet("/", GetWallet);
    }

    private static async Task<IResult> TopUp(
        Guid studentId, TopUpRequest request, MonolithDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = WalletRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var now = clock.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO wallet.accounts (student_id, balance) VALUES ({studentId}, {request.Amount})
            ON CONFLICT (student_id) DO UPDATE SET balance = wallet.accounts.balance + EXCLUDED.balance
            """, ct);

        db.Set<WalletTransaction>().Add(new WalletTransaction
        {
            Id = Guid.CreateVersion7(now),
            StudentId = studentId,
            Amount = request.Amount,
            Kind = WalletTransactionKind.TopUp,
            CreatedAt = now
        });
        await db.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);

        return Results.Ok(await ReadWalletAsync(studentId, db, ct));
    }

    private static async Task<IResult> GetWallet(Guid studentId, MonolithDbContext db, CancellationToken ct) =>
        Results.Ok(await ReadWalletAsync(studentId, db, ct));

    private static async Task<WalletResponse> ReadWalletAsync(Guid studentId, MonolithDbContext db, CancellationToken ct)
    {
        var balance = await db.Set<WalletAccount>()
            .Where(a => a.StudentId == studentId)
            .Select(a => (long?)a.Balance)
            .SingleOrDefaultAsync(ct) ?? 0;

        var transactions = await db.Set<WalletTransaction>()
            .AsNoTracking()
            .Where(t => t.StudentId == studentId)
            .OrderByDescending(t => t.Id)
            .Take(WalletRules.TransactionsShown)
            .Select(t => new WalletTransactionResponse(t.Id, t.Amount, t.Kind, t.EnrollmentId, t.CreatedAt))
            .ToListAsync(ct);

        return new WalletResponse(studentId, balance, transactions);
    }
}
