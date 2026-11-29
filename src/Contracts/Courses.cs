namespace TwinCourse.Contracts;

public sealed record CreateCourseRequest(string Title, int PriceCredits, int Capacity);

public sealed record CourseResponse(Guid Id, string Title, int PriceCredits, int Capacity, int SeatsLeft);
