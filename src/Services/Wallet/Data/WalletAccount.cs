using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Wallet.Data;

public sealed class WalletAccount
{
    public Guid StudentId { get; init; }
    public long Balance { get; init; }
}

internal sealed class WalletAccountConfiguration : IEntityTypeConfiguration<WalletAccount>
{
    public void Configure(EntityTypeBuilder<WalletAccount> builder)
    {
        builder.ToTable("accounts", table => table.HasCheckConstraint("ck_accounts_balance", "balance >= 0"));
        builder.HasKey(a => a.StudentId);
    }
}
