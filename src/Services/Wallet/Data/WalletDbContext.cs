using Microsoft.EntityFrameworkCore;

namespace TwinCourse.Wallet.Data;

public sealed class WalletDbContext(DbContextOptions<WalletDbContext> options) : DbContext(options)
{
    public DbSet<WalletAccount> Accounts => Set<WalletAccount>();

    public DbSet<WalletTransaction> Transactions => Set<WalletTransaction>();

    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("wallet");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WalletDbContext).Assembly);
    }
}
