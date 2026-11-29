using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Monolith.Modules.Wallet.Internal;

internal sealed class WalletAccountConfiguration : IEntityTypeConfiguration<WalletAccount>
{
    public void Configure(EntityTypeBuilder<WalletAccount> builder)
    {
        builder.ToTable("accounts", "wallet", table =>
            table.HasCheckConstraint("ck_accounts_balance", "balance >= 0"));
        builder.HasKey(a => a.StudentId);
    }
}

internal sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("transactions", "wallet");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(t => t.EnrollmentId).IsUnique();
        builder.HasIndex(t => new { t.StudentId, t.Id });
    }
}
