using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class IndexModel : PageModel
{
    public IActionResult OnGet()
    {
        return AuthSession.IsAuthenticated(HttpContext)
            ? RedirectToPage("/Booking")
            : RedirectToPage("/Login");
    }
}
