using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using SleepOps.Models;
using SleepOps.Services;

namespace SleepOps.Pages;

public sealed class UsersModel : PageModel
{
    private readonly UserRepository _users;
    private readonly UserMailer _mailer;

    public UsersModel(UserRepository users, UserMailer mailer)
    {
        _users = users;
        _mailer = mailer;
    }

    [BindProperty]
    public CreateUserInput CreateInput { get; set; } = new();

    [BindProperty]
    public ResetPasswordInput ResetInput { get; set; } = new();

    public IReadOnlyList<AppUser> Users { get; private set; } = [];
    public string? StatusMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostCreateAsync()
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        ClearModelStateFor(nameof(ResetInput), "UserId", "NewPassword");
        if (!ModelState.IsValid)
        {
            StatusMessage = "User provisioning blocked by validation controls.";
            await LoadAsync();
            return Page();
        }

        try
        {
            var user = await _users.CreateAsync(CreateInput.Email, CreateInput.Password, CreateInput.Role);
            await _mailer.SendWelcomeAsync(user, CreateInput.Password);
            StatusMessage = $"User {user.Email} created. Guest Credentials have been sent.";
            CreateInput = new CreateUserInput();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            ModelState.AddModelError("CreateInput.Email", "A user with this email address already exists.");
        }

        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostResetPasswordAsync()
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        ClearModelStateFor(nameof(CreateInput), "Email", "Password", "Role");
        if (!ModelState.IsValid)
        {
            StatusMessage = "Password update blocked by validation controls.";
            await LoadAsync();
            return Page();
        }

        var user = await _users.FindByIdAsync(ResetInput.UserId);
        if (user is not null)
        {
            await _users.SetPasswordAsync(user.Id, ResetInput.NewPassword, mustChangePassword: true);
            await _mailer.SendPasswordResetAsync(user, ResetInput.NewPassword);
            StatusMessage = $"Password for {user.Email} updated and sent.";
        }

        ResetInput = new ResetPasswordInput();
        await LoadAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int userId)
    {
        if (!AuthSession.IsAdmin(HttpContext))
        {
            return RedirectToPage("/Login");
        }
        if (AuthSession.MustChangePassword(HttpContext))
        {
            return RedirectToPage("/ChangePassword");
        }

        if (AuthSession.GetUserId(HttpContext) == userId)
        {
            StatusMessage = "Deleting your own admin account is blocked by Household Continuity Controls.";
            await LoadAsync();
            return Page();
        }

        await _users.DeleteAsync(userId);
        StatusMessage = "User removed from Guest Credential Registry.";
        await LoadAsync();
        return Page();
    }

    private async Task LoadAsync()
    {
        Users = await _users.GetAllAsync();
    }

    private void ClearModelStateFor(string prefix, params string[] additionalKeys)
    {
        foreach (var key in ModelState.Keys
            .Where(key => key == prefix ||
                key.StartsWith(prefix + ".", StringComparison.Ordinal) ||
                additionalKeys.Contains(key))
            .ToList())
        {
            ModelState.Remove(key);
        }
    }

    public sealed class CreateUserInput
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(8, ErrorMessage = "Passwords need at least 8 characters.")]
        public string Password { get; set; } = string.Empty;

        public UserRole Role { get; set; } = UserRole.User;
    }

    public sealed class ResetPasswordInput
    {
        [Range(1, int.MaxValue)]
        public int UserId { get; set; }

        [Required]
        [MinLength(8, ErrorMessage = "Passwords need at least 8 characters.")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
