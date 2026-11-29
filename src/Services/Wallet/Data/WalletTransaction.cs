using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TwinCourse.Contracts;

namespace TwinCourse.Wallet.Data;

public sealed class WalletTransaction
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public long Amount { get; init; }
    public WalletTransactionKind Kind { get; init; }
    public Guid? EnrollmentId { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

internal sealed class WalletTransactionConfiguration : IEntityTypeConfiguration<WalletTransaction>
{
    public void Configure(EntityTypeBuilder<WalletTransaction> builder)
    {
        builder.ToTable("transactions");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Kind).HasConversion<string>().HasMaxLength(20);
        builder.HasIndex(t => t.EnrollmentId).IsUnique();
        builder.HasIndex(t => new { t.StudentId, t.Id });
    }
}
