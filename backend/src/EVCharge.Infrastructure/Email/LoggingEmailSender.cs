using EVCharge.Core.Common;
using Microsoft.Extensions.Logging;

namespace EVCharge.Infrastructure.Email;

/// <summary>
/// Development stand-in for an SMTP sender: writes each message to the log instead of sending it.
/// Swap it for a real sender in <c>AddInfrastructure</c> once there is a mail service.
/// </summary>
public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        logger.LogWarning("E-posta (gönderilmedi, yalnızca loglandı)\nKime: {To}\nKonu: {Subject}\n\n{Body}",
            to, subject, body);
        return Task.CompletedTask;
    }
}
