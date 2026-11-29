using TwinCourse.Monolith.Modules.Enrollment.Internal;

namespace TwinCourse.Monolith.Modules.Enrollment;

public static class EnrollmentModule
{
    public static IEndpointRouteBuilder MapEnrollmentModule(this IEndpointRouteBuilder app)
    {
        EnrollmentEndpoints.Map(app);
        return app;
    }
}
