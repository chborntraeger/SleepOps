using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class BookingModel : PageModel
{
    private readonly BookingRepository _repository;
    private readonly UserRepository _users;
    private readonly UserMailer _mailer;

    public BookingModel(BookingRepository repository, UserRepository users, UserMailer mailer)
    {
        _repository = repository;
        _users = users;
        _mailer = mailer;
    }

    [BindProperty]
    public BookingInput Input { get; set; } = new()
    {
        ArrivalDate = DateOnly.FromDateTime(DateTime.Today),
        DepartureDate = DateOnly.FromDateTime(DateTime.Today.AddDays(1)),
        GuestCount = 1
    };

    public string TodayIso => DateOnly.FromDateTime(DateTime.Today).ToString("O");
    public string TomorrowIso => DateOnly.FromDateTime(DateTime.Today.AddDays(1)).ToString("O");
    public IReadOnlyList<BookingRequest> Conflicts { get; private set; } = [];

    public IActionResult OnGet()
    {
        if (!AuthSession.IsAuthenticated(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!AuthSession.IsAuthenticated(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        ValidateRequest();
        if (!ModelState.IsValid)
        {
            return Page();
        }

        Conflicts = await _repository.FindOverlappingAsync(Input.ArrivalDate, Input.DepartureDate);

        var request = new BookingRequest
        {
            UserId = AuthSession.GetUserId(HttpContext),
            ArrivalDate = Input.ArrivalDate,
            DepartureDate = Input.DepartureDate,
            GuestCount = Input.GuestCount,
            BreakfastIncluded = Input.BreakfastIncluded,
            Comment = Input.Comment,
            Status = BookingStatus.Pending,
            HasConflict = Conflicts.Count > 0,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var id = await _repository.CreateAsync(request);
        request.Id = id;

        await NotifyAdminsAsync(request, Conflicts);

        return RedirectToPage("/Confirmation", new { id });
    }

    private async Task NotifyAdminsAsync(BookingRequest request, IReadOnlyList<BookingRequest> conflicts)
    {
        var admins = await _users.GetAdminsAsync();
        var requesterEmail = AuthSession.GetEmail(HttpContext);

        foreach (var admin in admins)
        {
            await _mailer.SendBookingRequestNotificationAsync(admin, request, requesterEmail, conflicts);
        }
    }

    private void ValidateRequest()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (Input.ArrivalDate < today)
        {
            ModelState.AddModelError("Input.ArrivalDate", "Arrival Date cannot be in the past.");
        }

        if (Input.DepartureDate <= Input.ArrivalDate)
        {
            ModelState.AddModelError("Input.DepartureDate", "Departure Date must be after Arrival Date.");
        }
    }

    public sealed class BookingInput
    {
        [Required]
        public DateOnly ArrivalDate { get; set; }

        [Required]
        public DateOnly DepartureDate { get; set; }

        [Range(1, 5, ErrorMessage = "Guest Count must be between 1 and 5.")]
        public int GuestCount { get; set; } = 1;

        public bool BreakfastIncluded { get; set; }

        [StringLength(800, ErrorMessage = "Operational Notes must stay below 800 characters.")]
        public string? Comment { get; set; }
    }
}
