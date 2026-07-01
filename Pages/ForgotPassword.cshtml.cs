using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class ForgotPasswordModel : PageModel
{
    private readonly UserRepository _users;
    private readonly UserMailer _mailer;

    public ForgotPasswordModel(UserRepository users, UserMailer mailer)
    {
        _users = users;
        _mailer = mailer;
    }

    [BindProperty]
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string? StatusMessage { get; private set; }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await _users.FindByEmailAsync(Email);
        var resetToken = await _users.CreatePasswordResetTokenAsync(Email);
        if (user is not null && resetToken is not null)
        {
            await _mailer.SendPasswordResetLinkAsync(user, resetToken);
        }

        StatusMessage = "If that email is registered, SleepOps has sent password reset instructions.";
        Email = string.Empty;
        return Page();
    }
}
