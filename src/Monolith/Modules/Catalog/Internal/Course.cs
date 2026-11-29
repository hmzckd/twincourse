namespace TwinCourse.Monolith.Modules.Catalog.Internal;

internal sealed class Course
{
    public Guid Id { get; init; }
    public required string Title { get; init; }
    public int PriceCredits { get; init; }
    public int Capacity { get; init; }
    public int SeatsTaken { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public int SeatsLeft => Capacity - SeatsTaken;
}
