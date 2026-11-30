namespace TwinCourse.Contracts;

public sealed record CreateCouponRequest(string Code, int PercentOff);

public sealed record CouponResponse(Guid CourseId, string Code, int PercentOff);

public static class CouponRules
{
    public const int CodeMaxLength = 20;
    public const int MaxPercentOff = 99;

    public static Dictionary<string, string[]> Validate(CreateCouponRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Code is null
            || request.Code.Length is < 3 or > CodeMaxLength
            || !request.Code.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9'))
        {
            errors["code"] = [$"Code must be 3 to {CodeMaxLength} capital letters or digits."];
        }

        if (request.PercentOff is < 1 or > MaxPercentOff)
        {
            errors["percentOff"] = [$"Percent off must be between 1 and {MaxPercentOff}."];
        }

        return errors;
    }

    public static int DiscountedPrice(int priceCredits, int percentOff) => priceCredits - priceCredits * percentOff / 100;
}
