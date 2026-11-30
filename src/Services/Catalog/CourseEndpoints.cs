using Microsoft.EntityFrameworkCore;
using Npgsql;
using TwinCourse.Catalog.Data;
using TwinCourse.Contracts;
using TwinCourse.Messaging;
using TwinCourse.ServiceDefaults;
using Wolverine.EntityFrameworkCore;

namespace TwinCourse.Catalog;

public static class CourseEndpoints
{
    public static void MapCourseEndpoints(this IEndpointRouteBuilder app)
    {
        var courses = app.MapGroup("/api/courses");

        courses.MapPost("/", CreateCourse);
        courses.MapGet("/", ListCourses);
        courses.MapGet("/{id:guid}", GetCourse);
        courses.MapPost("/{id:guid}/coupons", CreateCoupon);
    }

    private static async Task<IResult> CreateCourse(
        CreateCourseRequest request, IDbContextOutbox<CatalogDbContext> outbox, TimeProvider clock, CancellationToken ct)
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

        outbox.DbContext.Courses.Add(course);
        await outbox.PublishAsync(new CourseCreated(course.Id, course.Title, course.PriceCredits));
        await outbox.SaveChangesAndFlushMessagesAsync(ct);

        return Results.Created($"/api/courses/{course.Id}", course.ToResponse());
    }

    private static async Task<IResult> CreateCoupon(
        Guid id, CreateCouponRequest request, IDbContextOutbox<CatalogDbContext> outbox, TimeProvider clock, CancellationToken ct)
    {
        var errors = CouponRules.Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (!await outbox.DbContext.Courses.AnyAsync(c => c.Id == id, ct))
        {
            return Problems.NotFound(ErrorCodes.CourseNotFound, $"Course {id} does not exist.");
        }

        var coupon = new Coupon { CourseId = id, Code = request.Code, PercentOff = request.PercentOff, CreatedAt = clock.GetUtcNow() };
        outbox.DbContext.Coupons.Add(coupon);
        await outbox.PublishAsync(new CouponCreated(coupon.CourseId, coupon.Code, coupon.PercentOff));
        try
        {
            await outbox.SaveChangesAndFlushMessagesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Problems.Conflict(ErrorCodes.CouponExists, $"Course {id} already has a coupon {request.Code}.");
        }

        return Results.Created((string?)null, new CouponResponse(coupon.CourseId, coupon.Code, coupon.PercentOff));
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
