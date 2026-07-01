namespace SleepOps.Models;

public sealed class PasswordResetToken
{
    public string Token { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; init; }
}
