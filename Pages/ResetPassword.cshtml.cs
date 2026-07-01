using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class ResetPasswordModel : PageModel
{
    private readonly UserRepository _users;

    public ResetPasswordModel(UserRepository users)
    {
        _users = users;
    }

    [BindProperty(SupportsGet = true)]
    public string Token { get; set; } = string.Empty;

    [BindProperty]
    public ResetPasswordInput Input { get; set; } = new();

    public string? StatusMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        return await _users.FindByValidPasswordResetTokenAsync(Token) is null
            ? RedirectToPage("/ForgotPassword")
            : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _users.FindByValidPasswordResetTokenAsync(Token);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Reset link is invalid or expired.");
            return Page();
        }

        await _users.SetPasswordAsync(user.Id, Input.NewPassword);
        StatusMessage = "Password reset complete. You can now sign in.";
        Input = new ResetPasswordInput();
        return Page();
    }

    public sealed class ResetPasswordInput
    {
        [Required]
        [MinLength(12, ErrorMessage = "Passwords need at least 12 characters.")]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [Compare(nameof(NewPassword), ErrorMessage = "Password confirmation does not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
