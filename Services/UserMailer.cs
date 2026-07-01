using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;
using SleepOps.Models;

namespace SleepOps.Services;

public sealed class UserMailer
{
    private readonly MailOptions _options;
    private readonly ILogger<UserMailer> _logger;

    public UserMailer(IOptions<MailOptions> options, ILogger<UserMailer> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task SendWelcomeAsync(AppUser user, string plainTextPassword)
    {
        var subject = "SleepOps Guest Credentials";
        var body = $"""
            Hello,

            Your SleepOps account has been created.

            Email: {user.Email}
            Password: {plainTextPassword}
            Role: {user.Role}
            Portal: {GetPortalUrl()}

            Please treat these Guest Credentials with the seriousness appropriate for internal family hospitality infrastructure.

            SleepOps
            """;

        await SendAsync(user.Email, subject, body);
    }

    public async Task SendPasswordResetAsync(AppUser user, string plainTextPassword)
    {
        var subject = "SleepOps Guest Credentials updated";
        var body = $"""
            Hello,

            Your SleepOps password has been updated by an administrator.

            Email: {user.Email}
            Password: {plainTextPassword}
            Portal: {GetPortalUrl()}

            The Bed Allocation Service awaits your next Accommodation Request.

            SleepOps
            """;

        await SendAsync(user.Email, subject, body);
    }

    public async Task SendBookingRequestNotificationAsync(AppUser admin, BookingRequest request, string? requesterEmail)
    {
        var subject = $"SleepOps approval required: Request #{request.Id}";
        var body = $"""
            Hello,

            A new Accommodation Request has entered the Internal Approval Workflow.

            Request ID: {request.Id}
            Submitted by: {FormatRequester(requesterEmail)}
            Arrival Date: {request.ArrivalDate:dd MMM yyyy}
            Departure Date: {request.DepartureDate:dd MMM yyyy}
            Guest Capacity: {request.GuestCount}
            Breakfast Provisioning: {(request.BreakfastIncluded ? "Included" : "Self-managed")}
            Status: {request.Status}
            Operational Notes: {FormatComment(request.Comment)}

            Operations Console: {GetPortalUrl("/ops")}

            Please assess bed availability, breakfast logistics and general household mood.

            SleepOps
            """;

        await SendAsync(admin.Email, subject, body);
    }

    private async Task SendAsync(string recipientEmail, string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(_options.Host))
        {
            _logger.LogInformation(
                "SleepOps email fallback. To={Recipient}; Subject={Subject}; Body={Body}",
                recipientEmail,
                subject,
                body);
            return;
        }

        using var message = new MailMessage
        {
            From = new MailAddress(_options.SenderEmail, _options.SenderName),
            Subject = subject,
            Body = body
        };
        message.To.Add(recipientEmail);

        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(_options.Username))
        {
            client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }

        await client.SendMailAsync(message);
    }

    private string GetPortalUrl(string path = "")
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.PortalUrl)
            ? "http://localhost:5387"
            : _options.PortalUrl.Trim();

        return string.IsNullOrWhiteSpace(path)
            ? baseUrl
            : $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
    }

    private static string FormatRequester(string? requesterEmail)
    {
        return string.IsNullOrWhiteSpace(requesterEmail)
            ? "Unknown guest principal"
            : requesterEmail;
    }

    private static string FormatComment(string? comment)
    {
        return string.IsNullOrWhiteSpace(comment)
            ? "None"
            : comment.Trim();
    }
}
