using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class LoginModel : PageModel
{
    private readonly UserRepository _users;
    private readonly PasswordHasher _passwordHasher;

    public LoginModel(UserRepository users, PasswordHasher passwordHasher)
    {
        _users = users;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    [Required(ErrorMessage = "Email address is required.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    public string Email { get; set; } = string.Empty;

    [BindProperty]
    [Required(ErrorMessage = "Password is required.")]
    public string Password { get; set; } = string.Empty;

    public string? ErrorMessage { get; private set; }

    public IActionResult OnGet()
    {
        return AuthSession.IsAuthenticated(HttpContext)
            ? RedirectToPage("/Booking")
            : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _users.FindByEmailAsync(Email);
        if (user is null || !_passwordHasher.Verify(Password, user.PasswordHash))
        {
            ErrorMessage = "Access denied. Please verify your guest credentials.";
            return Page();
        }

        AuthSession.SignIn(HttpContext, user);
        if (user.MustChangePassword)
        {
            return RedirectToPage("/ChangePassword");
        }

        return RedirectToPage("/Booking");
    }

    public IActionResult OnPostLogout()
    {
        AuthSession.SignOut(HttpContext);
        return RedirectToPage("/Login");
    }
}
