namespace SleepOps.Models;

public sealed class CalendarMonth
{
    public DateOnly Month { get; init; }
    public DateOnly PreviousMonth => Month.AddMonths(-1);
    public DateOnly NextMonth => Month.AddMonths(1);
    public IReadOnlyList<IReadOnlyList<CalendarDay>> Weeks { get; init; } = [];

    public static CalendarMonth Build(DateOnly month, IReadOnlyList<BookingRequest> requests)
    {
        var firstOfMonth = new DateOnly(month.Year, month.Month, 1);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var offsetFromMonday = ((int)firstOfMonth.DayOfWeek + 6) % 7;
        var firstVisibleDay = firstOfMonth.AddDays(-offsetFromMonday);
        var weeks = new List<IReadOnlyList<CalendarDay>>();

        for (var weekIndex = 0; weekIndex < 6; weekIndex++)
        {
            var days = new List<CalendarDay>();
            for (var dayIndex = 0; dayIndex < 7; dayIndex++)
            {
                var date = firstVisibleDay.AddDays((weekIndex * 7) + dayIndex);
                days.Add(new CalendarDay
                {
                    Date = date,
                    IsCurrentMonth = date.Month == firstOfMonth.Month,
                    IsToday = date == today,
                    Requests = requests
                        .Where(request => IsNightWithinRequest(date, request))
                        .OrderBy(request => request.ArrivalDate)
                        .ThenBy(request => request.Id)
                        .ToList()
                });
            }

            weeks.Add(days);
        }

        return new CalendarMonth
        {
            Month = firstOfMonth,
            Weeks = weeks
        };
    }

    private static bool IsNightWithinRequest(DateOnly date, BookingRequest request)
    {
        return date >= request.ArrivalDate && date < request.DepartureDate;
    }
}
