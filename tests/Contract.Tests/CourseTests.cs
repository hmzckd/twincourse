using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class CourseTests
{
    private readonly TwinCourseApp app;

    public CourseTests(TwinCourseApp app)
    {
        this.app = app;
        app.Requires(Feature.Courses);
    }

    [Fact]
    public async Task Creating_a_course_returns_201_with_its_location_and_every_seat_free()
    {
        var response = await app.Client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest("  Intro to SQL  ", 250, 30), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var course = await response.Content.ReadFromJsonAsync<CourseResponse>(Api.Json, Api.Ct);
        Assert.NotNull(course);
        Assert.Equal($"/api/courses/{course.Id}", response.Headers.Location?.OriginalString);
        Assert.Equal(new CourseResponse(course.Id, "Intro to SQL", 250, 30, 30), course);
    }

    [Fact]
    public async Task A_created_course_can_be_read_back_and_is_in_the_list()
    {
        var created = await app.Client.CreateCourseAsync(priceCredits: 90, capacity: 12);

        var read = await app.Client.GetCourseAsync(created.Id);
        var list = await app.Client.GetFromJsonAsync<List<CourseResponse>>("/api/courses", Api.Json, Api.Ct);

        Assert.Equal(created, read);
        Assert.Contains(created, list!);
    }

    [Fact]
    public async Task An_unknown_course_returns_404_with_a_problem_code()
    {
        var response = await app.Client.GetAsync($"/api/courses/{Guid.NewGuid()}", Api.Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        Assert.Equal(ErrorCodes.CourseNotFound, problem.GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("", 100, 10, "title")]
    [InlineData("SQL", 0, 10, "priceCredits")]
    [InlineData("SQL", 100, 0, "capacity")]
    [InlineData("SQL", 100, 10_001, "capacity")]
    public async Task An_invalid_course_returns_400_naming_the_bad_field(string title, int price, int capacity, string field)
    {
        var response = await app.Client.PostAsJsonAsync("/api/courses",
            new CreateCourseRequest(title, price, capacity), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _));
    }
}
