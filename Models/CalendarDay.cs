namespace SleepOps.Models;

public sealed class CalendarDay
{
    public DateOnly Date { get; init; }
    public bool IsCurrentMonth { get; init; }
    public bool IsToday { get; init; }
    public IReadOnlyList<BookingRequest> Requests { get; init; } = [];
}
