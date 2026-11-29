using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Wallet.Data;

public enum PaymentStatus
{
    Paid,
    Rejected
}

public sealed class Payment
{
    public Guid EnrollmentId { get; init; }
    public Guid StudentId { get; init; }
    public long Amount { get; init; }
    public PaymentStatus Status { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

internal sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments");
        builder.HasKey(p => p.EnrollmentId);
        builder.Property(p => p.EnrollmentId).ValueGeneratedNever();
        builder.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
    }
}
