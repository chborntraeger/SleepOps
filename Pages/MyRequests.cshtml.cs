using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class MyRequestsModel : PageModel
{
    private readonly BookingRepository _repository;

    public MyRequestsModel(BookingRepository repository)
    {
        _repository = repository;
    }

    public IReadOnlyList<BookingRequest> Requests { get; private set; } = [];
    public CalendarMonth Calendar { get; private set; } = CalendarMonth.Build(DateOnly.FromDateTime(DateTime.Today), []);

    public async Task<IActionResult> OnGetAsync(int? year, int? month)
    {
        var userId = AuthSession.GetUserId(HttpContext);
        if (!userId.HasValue)
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        Requests = await _repository.GetByUserIdAsync(userId.Value);
        Calendar = CalendarMonth.Build(ResolveMonth(year, month), Requests);
        return Page();
    }

    private static DateOnly ResolveMonth(int? year, int? month)
    {
        if (year is >= 1 and <= 9999 && month is >= 1 and <= 12)
        {
            return new DateOnly(year.Value, month.Value, 1);
        }

        return DateOnly.FromDateTime(DateTime.Today);
    }
}
