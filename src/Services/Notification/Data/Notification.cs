using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Notification.Data;

public sealed class Notification
{
    public Guid Id { get; init; }
    public Guid StudentId { get; init; }
    public Guid EnrollmentId { get; init; }
    public required string Message { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
}

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Message).HasMaxLength(500);
        builder.HasIndex(n => n.EnrollmentId).IsUnique();
        builder.HasIndex(n => new { n.StudentId, n.Id });
    }
}
