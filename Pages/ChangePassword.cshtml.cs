using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class ChangePasswordModel : PageModel
{
    private readonly UserRepository _users;
    private readonly PasswordHasher _passwordHasher;

    public ChangePasswordModel(UserRepository users, PasswordHasher passwordHasher)
    {
        _users = users;
        _passwordHasher = passwordHasher;
    }

    [BindProperty]
    public ChangePasswordInput Input { get; set; } = new();

    public string? StatusMessage { get; private set; }

    public IActionResult OnGet()
    {
        return AuthSession.IsAuthenticated(HttpContext)
            ? Page()
            : RedirectToPage("/Login");
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var userId = AuthSession.GetUserId(HttpContext);
        if (!userId.HasValue)
        {
            return RedirectToPage("/Login");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _users.FindByIdAsync(userId.Value);
        if (user is null || !_passwordHasher.Verify(Input.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError("Input.CurrentPassword", "Current password is not correct.");
            return Page();
        }

        await _users.SetPasswordAsync(user.Id, Input.NewPassword);
        AuthSession.MarkPasswordChanged(HttpContext);
        StatusMessage = "Password updated. Hospitality perimeter refreshed.";
        Input = new ChangePasswordInput();
        return Page();
    }

    public sealed class ChangePasswordInput
    {
        [Required]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [MinLength(12, ErrorMessage = "Passwords need at least 12 characters.")]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NewPassword), ErrorMessage = "Password confirmation does not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
