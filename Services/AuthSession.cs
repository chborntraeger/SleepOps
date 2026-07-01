namespace SleepOps.Services;

using SleepOps.Models;

public static class AuthSession
{
    private const string UserIdKey = "SleepOps.UserId";
    private const string UserEmailKey = "SleepOps.UserEmail";
    private const string UserRoleKey = "SleepOps.UserRole";
    private const string MustChangePasswordKey = "SleepOps.MustChangePassword";

    public static bool IsAuthenticated(HttpContext httpContext)
    {
        return httpContext.Session.GetInt32(UserIdKey).HasValue;
    }

    public static bool IsAdmin(HttpContext httpContext)
    {
        return httpContext.Session.GetString(UserRoleKey) == UserRole.Admin.ToString();
    }

    public static int? GetUserId(HttpContext httpContext)
    {
        return httpContext.Session.GetInt32(UserIdKey);
    }

    public static string? GetEmail(HttpContext httpContext)
    {
        return httpContext.Session.GetString(UserEmailKey);
    }

    public static bool MustChangePassword(HttpContext httpContext)
    {
        return httpContext.Session.GetString(MustChangePasswordKey) == "true";
    }

    public static void MarkPasswordChanged(HttpContext httpContext)
    {
        httpContext.Session.SetString(MustChangePasswordKey, "false");
    }

    public static void SignIn(HttpContext httpContext, AppUser user)
    {
        httpContext.Session.SetInt32(UserIdKey, user.Id);
        httpContext.Session.SetString(UserEmailKey, user.Email);
        httpContext.Session.SetString(UserRoleKey, user.Role.ToString());
        httpContext.Session.SetString(MustChangePasswordKey, user.MustChangePassword ? "true" : "false");
    }

    public static void SignOut(HttpContext httpContext)
    {
        httpContext.Session.Remove(UserIdKey);
        httpContext.Session.Remove(UserEmailKey);
        httpContext.Session.Remove(UserRoleKey);
        httpContext.Session.Remove(MustChangePasswordKey);
    }
}
