namespace TwinCourse.Contracts;

public static class CourseRules
{
    public const int TitleMaxLength = 200;
    public const int MaxPriceCredits = 100_000;
    public const int MaxCapacity = 10_000;

    public static Dictionary<string, string[]> Validate(CreateCourseRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Trim().Length > TitleMaxLength)
        {
            errors["title"] = [$"Title is required and can be at most {TitleMaxLength} characters."];
        }

        if (request.PriceCredits is < 1 or > MaxPriceCredits)
        {
            errors["priceCredits"] = [$"Price must be between 1 and {MaxPriceCredits} credits."];
        }

        if (request.Capacity is < 1 or > MaxCapacity)
        {
            errors["capacity"] = [$"Capacity must be between 1 and {MaxCapacity}."];
        }

        return errors;
    }
}
