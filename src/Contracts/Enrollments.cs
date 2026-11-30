using System.Text.Json.Serialization;

namespace TwinCourse.Contracts;

public sealed record EnrollRequest(Guid StudentId, Guid CourseId, string? CouponCode = null);

public sealed record EnrollmentResponse(
    Guid Id,
    Guid StudentId,
    Guid CourseId,
    int PriceCredits,
    EnrollmentStatus Status,
    RejectReason? RejectReason,
    DateTimeOffset CreatedAt);

[JsonConverter(typeof(JsonStringEnumConverter<EnrollmentStatus>))]
public enum EnrollmentStatus
{
    [JsonStringEnumMemberName("PENDING")] Pending,
    [JsonStringEnumMemberName("CONFIRMED")] Confirmed,
    [JsonStringEnumMemberName("REJECTED")] Rejected
}

[JsonConverter(typeof(JsonStringEnumConverter<RejectReason>))]
public enum RejectReason
{
    [JsonStringEnumMemberName("COURSE_FULL")] CourseFull,
    [JsonStringEnumMemberName("INSUFFICIENT_CREDITS")] InsufficientCredits
}

public static class EnrollmentRules
{
    public static Dictionary<string, string[]> Validate(EnrollRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.StudentId == Guid.Empty)
        {
            errors["studentId"] = ["Student id is required."];
        }

        if (request.CourseId == Guid.Empty)
        {
            errors["courseId"] = ["Course id is required."];
        }

        return errors;
    }
}
