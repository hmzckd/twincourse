using System.Text.Json.Serialization;

namespace TwinCourse.Contracts;

public sealed record TopUpRequest(long Amount);

public sealed record WalletResponse(Guid StudentId, long Balance, IReadOnlyList<WalletTransactionResponse> Transactions);

public sealed record WalletTransactionResponse(Guid Id, long Amount, WalletTransactionKind Kind, Guid? EnrollmentId, DateTimeOffset CreatedAt);

[JsonConverter(typeof(JsonStringEnumConverter<WalletTransactionKind>))]
public enum WalletTransactionKind
{
    [JsonStringEnumMemberName("TOP_UP")] TopUp,
    [JsonStringEnumMemberName("ENROLLMENT")] Enrollment
}

public static class WalletRules
{
    public const long MaxTopUp = 1_000_000;
    public const int TransactionsShown = 50;

    public static Dictionary<string, string[]> Validate(TopUpRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Amount is < 1 or > MaxTopUp)
        {
            errors["amount"] = [$"Amount must be between 1 and {MaxTopUp} credits."];
        }

        return errors;
    }
}
