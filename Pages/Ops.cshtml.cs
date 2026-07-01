using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class OpsModel : PageModel
{
    private readonly BookingRepository _repository;

    public OpsModel(BookingRepository repository)
    {
        _repository = repository;
    }

    public IReadOnlyList<BookingRequest> Requests { get; private set; } = [];
    public CalendarMonth Calendar { get; private set; } = CalendarMonth.Build(DateOnly.FromDateTime(DateTime.Today), []);

    public async Task<IActionResult> OnGetAsync(int? year, int? month)
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        Requests = await _repository.GetAllAsync();
        Calendar = CalendarMonth.Build(ResolveMonth(year, month), Requests);
        return Page();
    }

    public async Task<IActionResult> OnPostStatusAsync()
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        if (TryReadRequestId(out var requestId) &&
            Enum.TryParse<BookingStatus>(Request.Form["newStatus"], out var newStatus))
        {
            await _repository.UpdateStatusAsync(requestId, newStatus);
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        if (TryReadRequestId(out var requestId))
        {
            await _repository.DeleteAsync(requestId);
        }

        return RedirectToPage();
    }

    private bool TryReadRequestId(out int requestId)
    {
        return int.TryParse(Request.Form["requestId"], out requestId);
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
