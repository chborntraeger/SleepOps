namespace SleepOps.Models;

public sealed class BookingRequest
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public DateOnly ArrivalDate { get; set; }
    public DateOnly DepartureDate { get; set; }
    public int GuestCount { get; set; }
    public bool BreakfastIncluded { get; set; }
    public string? Comment { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    public bool HasConflict { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
