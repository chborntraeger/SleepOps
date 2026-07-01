using System.Text;
using System.Text.Encodings.Web;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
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
        var subject = "SleepOps access created - password change required";
        var textBody = $"""
            Hello,

            Your SleepOps account has been created.

            Email: {user.Email}
            Password: {plainTextPassword}
            Role: {user.Role}
            Portal: {GetPortalUrl()}

            Please sign in and change this initial password.

            SleepOps
            """;

        var htmlBody = BuildHtml("SleepOps account created", $"""
            <p>Your SleepOps account has been created.</p>
            {BuildDefinitionList([
                ("Email", user.Email),
                ("Initial password", plainTextPassword),
                ("Role", user.Role.ToString()),
                ("Portal", Link(GetPortalUrl(), GetPortalUrl()))
            ])}
            <p>Please sign in and change this initial password.</p>
            """);

        await SendAsync(user.Email, subject, textBody, htmlBody);
    }

    public async Task SendPasswordResetAsync(AppUser user, string plainTextPassword)
    {
        var subject = "SleepOps password updated by administrator";
        var textBody = $"""
            Hello,

            Your SleepOps password has been updated by an administrator.

            Email: {user.Email}
            Password: {plainTextPassword}
            Portal: {GetPortalUrl()}

            The Bed Allocation Service awaits your next Accommodation Request.

            SleepOps
            """;

        var htmlBody = BuildHtml("Password updated", $"""
            <p>Your SleepOps password has been updated by an administrator.</p>
            {BuildDefinitionList([
                ("Email", user.Email),
                ("Temporary password", plainTextPassword),
                ("Portal", Link(GetPortalUrl(), GetPortalUrl()))
            ])}
            <p>Please sign in and change this temporary password.</p>
            """);

        await SendAsync(user.Email, subject, textBody, htmlBody);
    }

    public async Task SendPasswordResetLinkAsync(AppUser user, PasswordResetToken resetToken)
    {
        var resetUrl = GetPortalUrl($"/ResetPassword?token={Uri.EscapeDataString(resetToken.Token)}");
        var subject = "SleepOps password reset link";
        var textBody = $"""
            Hello,

            A password reset was requested for your SleepOps account.

            Reset link: {resetUrl}
            Expires: {resetToken.ExpiresAt.ToLocalTime():dd MMM yyyy HH:mm}

            If you did not request this, you can ignore this message.

            SleepOps
            """;

        var htmlBody = BuildHtml("Password reset requested", $"""
            <p>A password reset was requested for your SleepOps account.</p>
            {BuildDefinitionList([
                ("Email", user.Email),
                ("Reset link", Link(resetUrl, "Reset password")),
                ("Expires", resetToken.ExpiresAt.ToLocalTime().ToString("dd MMM yyyy HH:mm"))
            ])}
            <p>If you did not request this, you can ignore this message.</p>
            """);

        await SendAsync(user.Email, subject, textBody, htmlBody);
    }

    public async Task SendBookingRequestNotificationAsync(
        AppUser admin,
        BookingRequest request,
        string? requesterEmail,
        IReadOnlyList<BookingRequest> conflicts)
    {
        await SendBookingRequestWorkflowNotificationAsync(
            admin,
            request,
            requesterEmail,
            conflicts,
            "A new Accommodation Request has entered the Internal Approval Workflow.",
            "Approval required",
            "Review request");
    }

    public async Task SendBookingRequestUpdatedNotificationAsync(
        AppUser admin,
        BookingRequest request,
        string? requesterEmail,
        IReadOnlyList<BookingRequest> conflicts)
    {
        await SendBookingRequestWorkflowNotificationAsync(
            admin,
            request,
            requesterEmail,
            conflicts,
            "An Accommodation Request was changed and has re-entered the Internal Approval Workflow.",
            "Update approval required",
            "Review updated request");
    }

    private async Task SendBookingRequestWorkflowNotificationAsync(
        AppUser admin,
        BookingRequest request,
        string? requesterEmail,
        IReadOnlyList<BookingRequest> conflicts,
        string intro,
        string approvalSubject,
        string actionLabel)
    {
        var approvalUrl = GetPortalUrl($"/ops?year={request.ArrivalDate.Year}&month={request.ArrivalDate.Month}");
        var subjectPrefix = conflicts.Count > 0 ? "Conflict warning" : approvalSubject;
        var subject = $"SleepOps {subjectPrefix}: Request #{request.Id}";
        var textBody = $"""
            Hello,

            {intro}

            Request ID: {request.Id}
            Submitted by: {FormatRequester(requesterEmail)}
            Arrival Date: {request.ArrivalDate:dd MMM yyyy}
            Departure Date: {request.DepartureDate:dd MMM yyyy}
            Guest Capacity: {request.GuestCount}
            Breakfast Provisioning: {(request.BreakfastIncluded ? "Included" : "Self-managed")}
            Status: {request.Status}
            Conflict Warning: {(conflicts.Count > 0 ? "Yes" : "No")}
            Operational Notes: {FormatComment(request.Comment)}

            Operations Console: {approvalUrl}

            Please assess bed availability, breakfast logistics and general household mood.

            SleepOps
            """;

        var htmlBody = BuildHtml(subjectPrefix, $"""
            <p>{HtmlEncoder.Default.Encode(intro)}</p>
            {BuildDefinitionList([
                ("Request ID", $"#{request.Id}"),
                ("Submitted by", FormatRequester(requesterEmail)),
                ("Arrival Date", request.ArrivalDate.ToString("dd MMM yyyy")),
                ("Departure Date", request.DepartureDate.ToString("dd MMM yyyy")),
                ("Guest Capacity", request.GuestCount.ToString()),
                ("Breakfast Provisioning", request.BreakfastIncluded ? "Included" : "Self-managed"),
                ("Status", request.Status.ToString()),
                ("Conflict Warning", conflicts.Count > 0 ? "Yes" : "No"),
                ("Operational Notes", FormatComment(request.Comment)),
                ("Operations Console", Link(approvalUrl, actionLabel))
            ])}
            {BuildConflictList(conflicts)}
            <p>Please assess bed availability, breakfast logistics and general household mood.</p>
            """);

        await SendAsync(admin.Email, subject, textBody, htmlBody);
    }

    private async Task SendAsync(string recipientEmail, string subject, string textBody, string htmlBody)
    {
        if (string.IsNullOrWhiteSpace(_options.Host))
        {
            _logger.LogInformation(
                "SleepOps email fallback because Mail:Host is empty. To={Recipient}; Subject={Subject}; Body={Body}; HtmlBody={HtmlBody}",
                recipientEmail,
                subject,
                textBody,
                htmlBody);
            return;
        }

        var secureSocketOptions = ResolveSecureSocketOptions();
        var usernameConfigured = !string.IsNullOrWhiteSpace(_options.Username);

        _logger.LogInformation(
            "Sending SleepOps email. To={Recipient}; Subject={Subject}; Host={Host}; Port={Port}; SmtpSecurity={SmtpSecurity}; Sender={Sender}; UsernameConfigured={UsernameConfigured}",
            recipientEmail,
            subject,
            _options.Host,
            _options.Port,
            secureSocketOptions,
            _options.SenderEmail,
            usernameConfigured);

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_options.SenderName, _options.SenderEmail));
        message.To.Add(MailboxAddress.Parse(recipientEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder
        {
            TextBody = textBody,
            HtmlBody = htmlBody
        }.ToMessageBody();

        using var client = new SmtpClient();
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, secureSocketOptions);

            if (usernameConfigured)
            {
                await client.AuthenticateAsync(_options.Username, _options.Password);
            }

            await client.SendAsync(message);
            await client.DisconnectAsync(true);

            _logger.LogInformation(
                "SleepOps email sent successfully. To={Recipient}; Subject={Subject}; Host={Host}; Port={Port}; SmtpSecurity={SmtpSecurity}",
                recipientEmail,
                subject,
                _options.Host,
                _options.Port,
                secureSocketOptions);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "SleepOps email delivery failed. To={Recipient}; Subject={Subject}; Host={Host}; Port={Port}; SmtpSecurity={SmtpSecurity}; Sender={Sender}; UsernameConfigured={UsernameConfigured}",
                recipientEmail,
                subject,
                _options.Host,
                _options.Port,
                secureSocketOptions,
                _options.SenderEmail,
                usernameConfigured);
            throw;
        }
    }

    private SecureSocketOptions ResolveSecureSocketOptions()
    {
        if (Enum.TryParse<SecureSocketOptions>(_options.SmtpSecurity, ignoreCase: true, out var secureSocketOptions))
        {
            return secureSocketOptions;
        }

        throw new InvalidOperationException(
            $"Unknown Mail:SmtpSecurity value '{_options.SmtpSecurity}'. Allowed values: None, StartTlsWhenAvailable, StartTls, SslOnConnect.");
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

    private static string BuildHtml(string title, string body)
    {
        return $$"""
            <!doctype html>
            <html>
            <body style="margin:0;background:#0f172a;color:#e5edf8;font-family:Arial,sans-serif;">
              <div style="max-width:680px;margin:0 auto;padding:28px;">
                <p style="color:#22d3ee;font-size:12px;font-weight:700;text-transform:uppercase;">SleepOps</p>
                <h1 style="margin:0 0 18px;font-size:28px;">{{HtmlEncoder.Default.Encode(title)}}</h1>
                <div style="background:#172033;border:1px solid rgba(255,255,255,.12);border-radius:8px;padding:22px;line-height:1.55;">
                  {{body}}
                </div>
                <p style="color:#94a3b8;font-size:12px;margin-top:18px;">Bed Allocation Service notification</p>
              </div>
            </body>
            </html>
            """;
    }

    private static string BuildDefinitionList(IEnumerable<(string Label, string Value)> items)
    {
        var builder = new StringBuilder("<dl>");
        foreach (var item in items)
        {
            builder.Append("<dt style=\"color:#94a3b8;font-size:12px;text-transform:uppercase;margin-top:12px;\">")
                .Append(HtmlEncoder.Default.Encode(item.Label))
                .Append("</dt><dd style=\"margin:4px 0 0;font-size:16px;\">")
                .Append(item.Value)
                .Append("</dd>");
        }

        builder.Append("</dl>");
        return builder.ToString();
    }

    private static string Link(string href, string label)
    {
        return $"""<a style="color:#67e8f9;" href="{HtmlEncoder.Default.Encode(href)}">{HtmlEncoder.Default.Encode(label)}</a>""";
    }

    private static string BuildConflictList(IReadOnlyList<BookingRequest> conflicts)
    {
        if (conflicts.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder("<h2 style=\"font-size:18px;margin-top:22px;\">Overlapping requests</h2><ul>");
        foreach (var conflict in conflicts)
        {
            builder.Append("<li>#")
                .Append(conflict.Id)
                .Append(": ")
                .Append(HtmlEncoder.Default.Encode(conflict.ArrivalDate.ToString("dd MMM yyyy")))
                .Append(" - ")
                .Append(HtmlEncoder.Default.Encode(conflict.DepartureDate.ToString("dd MMM yyyy")))
                .Append(" (")
                .Append(HtmlEncoder.Default.Encode(conflict.Status.ToString()))
                .Append(")</li>");
        }

        builder.Append("</ul>");
        return builder.ToString();
    }
}
