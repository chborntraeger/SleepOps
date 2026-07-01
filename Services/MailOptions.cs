namespace SleepOps.Services;

public sealed class MailOptions
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string SmtpSecurity { get; set; } = "StartTlsWhenAvailable";
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = "sleepops@localhost";
    public string SenderName { get; set; } = "SleepOps";
    public string PortalUrl { get; set; } = "http://localhost:5387";
}
