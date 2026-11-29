namespace TwinCourse.Contract.Tests;

public enum Feature
{
    Courses,
    Wallet,
    Enrollment,
    Notifications,
    Rejections
}

public static class Features
{
    public static readonly IReadOnlySet<Feature> BuiltInServices = new HashSet<Feature> { Feature.Courses, Feature.Wallet, Feature.Enrollment, Feature.Notifications, Feature.Rejections };
}
