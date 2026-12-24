using System.Net;
using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace MagentaPress.Infrastructure.Email;

public interface IEmailSender
{
    /// <summary>Send one HTML email. Returns true if accepted by the SMTP server.</summary>
    Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>
/// SMTP email sender using the framework's SmtpClient. If Email:Host is not configured, it
/// logs the intended send and returns false instead of throwing, so the app runs fine before
/// SMTP credentials are provided.
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly EmailOptions _opt;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<EmailOptions> opt, ILogger<SmtpEmailSender> logger)
    {
        _opt = opt.Value; _logger = logger;
    }

    public async Task<bool> SendAsync(string toEmail, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (!_opt.IsConfigured)
        {
            _logger.LogWarning("Email not configured (Email:Host blank). Would have sent '{Subject}' to {To}.", subject, toEmail);
            return false;
        }

        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(_opt.FromAddress, _opt.FromName),
                Subject = subject,
                Body = htmlBody,
                IsBodyHtml = true
            };
            message.To.Add(toEmail);

            using var client = new SmtpClient(_opt.Host, _opt.Port)
            {
                // Order matters for System.Net.Mail: force Network delivery and disable default
                // credentials BEFORE assigning Credentials, otherwise the client can send MAIL FROM
                // before authenticating and relays like Brevo reject it with
                // "5.7.0 Please authenticate first".
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                EnableSsl = _opt.UseStartTls,
                Credentials = new NetworkCredential(_opt.Username, _opt.Password)
            };

            await client.SendMailAsync(message, ct);
            return true;
        }
        catch (Exception ex)
        {
            // Never let an email failure bubble up into a request; log and move on.
            _logger.LogError(ex, "Failed to send email '{Subject}' to {To}.", subject, toEmail);
            return false;
        }
    }
}
