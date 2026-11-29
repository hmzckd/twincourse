using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace TwinCourse.Monolith.Modules.Notification.Internal;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", "notification");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Message).HasMaxLength(500);
        builder.HasIndex(n => n.EnrollmentId).IsUnique();
        builder.HasIndex(n => new { n.StudentId, n.Id });
    }
}
