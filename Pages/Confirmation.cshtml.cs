using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class ConfirmationModel : PageModel
{
    private readonly BookingRepository _repository;

    public ConfirmationModel(BookingRepository repository)
    {
        _repository = repository;
    }

    public BookingRequest? Booking { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        if (!AuthSession.IsAuthenticated(HttpContext))
        {
            return RedirectToPage("/Login");
        }

        Booking = await _repository.GetByIdAsync(id);
        if (Booking is not null &&
            Booking.UserId.HasValue &&
            Booking.UserId != AuthSession.GetUserId(HttpContext) &&
            !AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/MyRequests");
        }

        return Booking is null ? RedirectToPage("/Booking") : Page();
    }
}
