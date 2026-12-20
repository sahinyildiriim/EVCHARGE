namespace EVCharge.Core.Common;

/// <summary>Sends transactional e-mail. Development logs messages instead of sending them.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}
