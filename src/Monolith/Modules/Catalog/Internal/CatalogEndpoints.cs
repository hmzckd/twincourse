using Microsoft.EntityFrameworkCore;
using TwinCourse.Contracts;
using TwinCourse.Monolith.Data;
using TwinCourse.ServiceDefaults;

namespace TwinCourse.Monolith.Modules.Catalog.Internal;

internal static class CatalogEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var courses = app.MapGroup("/api/courses");

        courses.MapPost("/", CreateCourse);
        courses.MapGet("/", ListCourses);
        courses.MapGet("/{id:guid}", GetCourse);
    }

    private static async Task<IResult> CreateCourse(
        CreateCourseRequest request, MonolithDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = CourseRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var now = clock.GetUtcNow();
        var course = new Course
        {
            Id = Guid.CreateVersion7(now),
            Title = request.Title.Trim(),
            PriceCredits = request.PriceCredits,
            Capacity = request.Capacity,
            CreatedAt = now
        };

        db.Set<Course>().Add(course);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/courses/{course.Id}", ToResponse(course));
    }

    private static async Task<IResult> ListCourses(MonolithDbContext db, CancellationToken ct)
    {
        var courses = await db.Set<Course>().AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

        return Results.Ok(courses.Select(ToResponse));
    }

    private static async Task<IResult> GetCourse(Guid id, MonolithDbContext db, CancellationToken ct)
    {
        var course = await db.Set<Course>().AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);

        return course is null
            ? Problems.NotFound(ErrorCodes.CourseNotFound, $"Course {id} does not exist.")
            : Results.Ok(ToResponse(course));
    }

    private static CourseResponse ToResponse(Course course) =>
        new(course.Id, course.Title, course.PriceCredits, course.Capacity, course.SeatsLeft);
}
