using System.Net;
using System.Net.Http.Json;
using TwinCourse.Contracts;

namespace TwinCourse.Contract.Tests;

public sealed class CouponTests(TwinCourseApp app)
{
    [Fact]
    public async Task Creating_a_coupon_returns_201_with_the_coupon()
    {
        var course = await app.Client.CreateCourseAsync();

        var response = await app.Client.PostAsJsonAsync($"/api/courses/{course.Id}/coupons",
            new CreateCouponRequest("SPRING25", 25), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(new CouponResponse(course.Id, "SPRING25", 25),
            await response.Content.ReadFromJsonAsync<CouponResponse>(Api.Json, Api.Ct));
    }

    [Fact]
    public async Task A_student_with_a_coupon_pays_the_discounted_price()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 80);
        await app.Client.CreateCouponAsync(course.Id, "HALF", 50);
        var studentId = await app.Client.StudentWithCreditsAsync(100);

        var enrollment = await app.Client.EnrollAndWaitAsync(studentId, course.Id, "HALF");

        Assert.Equal(EnrollmentStatus.Confirmed, enrollment.Status);
        Assert.Equal(40, enrollment.PriceCredits);
        Assert.Equal(60, (await app.Client.GetWalletAsync(studentId)).Balance);
        Assert.Equal(80, (await app.Client.GetCourseAsync(course.Id)).PriceCredits);
    }

    [Fact]
    public async Task A_coupon_lets_in_a_student_who_cannot_pay_the_full_price()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 80);
        await app.Client.CreateCouponAsync(course.Id, "QUARTER", 25);
        var studentId = await app.Client.StudentWithCreditsAsync(60);

        var enrollment = await app.Client.EnrollAndWaitAsync(studentId, course.Id, "QUARTER");

        Assert.Equal(EnrollmentStatus.Confirmed, enrollment.Status);
        Assert.Equal(0, (await app.Client.GetWalletAsync(studentId)).Balance);
    }

    [Fact]
    public async Task The_discount_is_rounded_down_so_a_price_never_drops_to_zero()
    {
        var course = await app.Client.CreateCourseAsync(priceCredits: 3);
        await app.Client.CreateCouponAsync(course.Id, "ALMOSTFREE", 99);
        var studentId = await app.Client.StudentWithCreditsAsync(10);

        var enrollment = await app.Client.EnrollAndWaitAsync(studentId, course.Id, "ALMOSTFREE");

        Assert.Equal(EnrollmentStatus.Confirmed, enrollment.Status);
        Assert.Equal(1, enrollment.PriceCredits);
    }

    [Fact]
    public async Task Creating_the_same_coupon_twice_returns_409()
    {
        var course = await app.Client.CreateCourseAsync();
        await app.Client.CreateCouponAsync(course.Id, "TWICE", 10);

        var response = await app.Client.PostAsJsonAsync($"/api/courses/{course.Id}/coupons",
            new CreateCouponRequest("TWICE", 20), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.CouponExists, (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_coupon_for_an_unknown_course_returns_404()
    {
        var response = await app.Client.PostAsJsonAsync($"/api/courses/{Guid.NewGuid()}/coupons",
            new CreateCouponRequest("NOWHERE", 10), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.CourseNotFound, (await response.ReadProblemAsync()).GetProperty("code").GetString());
    }

    [Theory]
    [InlineData("AB", 10)]
    [InlineData("spring", 10)]
    [InlineData("SPRING-25", 10)]
    [InlineData("ABCDEFGHIJKLMNOPQRSTU", 10)]
    [InlineData("SPRING", 0)]
    [InlineData("SPRING", 100)]
    public async Task An_invalid_coupon_returns_400(string code, int percentOff)
    {
        var course = await app.Client.CreateCourseAsync();

        var response = await app.Client.PostAsJsonAsync($"/api/courses/{course.Id}/coupons",
            new CreateCouponRequest(code, percentOff), Api.Json, Api.Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Enrolling_with_a_code_the_course_does_not_have_returns_404()
    {
        var withCoupon = await app.Client.CreateCourseAsync();
        var withoutCoupon = await app.Client.CreateCourseAsync();
        await app.Client.CreateCouponAsync(withCoupon.Id, "ONLYHERE", 10);
        var student = await app.Client.StudentWithCreditsAsync(500);
        await app.Client.EnrollAndWaitAsync(student, withCoupon.Id, "ONLYHERE");
        await app.Client.EnrollAndWaitAsync(student, withoutCoupon.Id);

        var unknownCode = await app.Client.PostAsJsonAsync("/api/enrollments",
            new EnrollRequest(Guid.NewGuid(), withCoupon.Id, "NOSUCHCODE"), Api.Json, Api.Ct);
        var otherCoursesCode = await app.Client.PostAsJsonAsync("/api/enrollments",
            new EnrollRequest(Guid.NewGuid(), withoutCoupon.Id, "ONLYHERE"), Api.Json, Api.Ct);

        foreach (var response in new[] { unknownCode, otherCoursesCode })
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(ErrorCodes.CouponNotFound, (await response.ReadProblemAsync()).GetProperty("code").GetString());
        }
    }
}
