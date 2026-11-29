using Microsoft.EntityFrameworkCore;
using TwinCourse.Catalog.Data;
using TwinCourse.Contracts;
using TwinCourse.ServiceDefaults;

namespace TwinCourse.Catalog;

public static class CourseEndpoints
{
    public static void MapCourseEndpoints(this IEndpointRouteBuilder app)
    {
        var courses = app.MapGroup("/api/courses");

        courses.MapPost("/", CreateCourse);
        courses.MapGet("/", ListCourses);
        courses.MapGet("/{id:guid}", GetCourse);
    }

    private static async Task<IResult> CreateCourse(
        CreateCourseRequest request, CatalogDbContext db, TimeProvider clock, CancellationToken ct)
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

        db.Courses.Add(course);
        await db.SaveChangesAsync(ct);

        return Results.Created($"/api/courses/{course.Id}", course.ToResponse());
    }

    private static async Task<IResult> ListCourses(CatalogDbContext db, CancellationToken ct)
    {
        var courses = await db.Courses.AsNoTracking().OrderBy(c => c.Id).ToListAsync(ct);

        return Results.Ok(courses.Select(c => c.ToResponse()));
    }

    private static async Task<IResult> GetCourse(Guid id, CatalogDbContext db, CancellationToken ct)
    {
        var course = await db.Courses.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);

        return course is null
            ? Problems.NotFound(ErrorCodes.CourseNotFound, $"Course {id} does not exist.")
            : Results.Ok(course.ToResponse());
    }
}
