namespace EVCharge.Core.Common;

/// <summary>
/// An expected failure of a business rule. The API turns it into a problem response with the
/// matching status code; <see cref="Exception.Message"/> is shown to the user, so it is Turkish.
/// </summary>
public abstract class AppException(string code, string message) : Exception(message)
{
    /// <summary>Stable machine-readable reason, e.g. <c>email_taken</c>, for clients to branch on.</summary>
    public string Code { get; } = code;
}

/// <summary>400: the request breaks a rule. <see cref="Errors"/> maps fields to messages.</summary>
public sealed class ValidationFailedException(
    string code,
    string message,
    IDictionary<string, string[]>? errors = null) : AppException(code, message)
{
    public IDictionary<string, string[]> Errors { get; } = errors ?? new Dictionary<string, string[]>();

    public static ValidationFailedException ForField(string code, string field, string message) =>
        new(code, message, new Dictionary<string, string[]> { [field] = [message] });
}

/// <summary>401: the caller could not be authenticated, e.g. a wrong password.</summary>
public sealed class UnauthorizedException(string code, string message) : AppException(code, message);

/// <summary>403: authenticated, but not allowed to do this.</summary>
public sealed class ForbiddenException(string code, string message) : AppException(code, message);

/// <summary>404: no such resource, or one the caller may not know exists.</summary>
public sealed class NotFoundException(string code, string message) : AppException(code, message);

/// <summary>409: the request clashes with the current state, e.g. an e-mail already in use.</summary>
public sealed class ConflictException(string code, string message) : AppException(code, message);

/// <summary>423: the account is locked after too many failed sign-ins.</summary>
public sealed class LockedException(string code, string message) : AppException(code, message);

/// <summary>402: the card was declined or the payment could not be taken.</summary>
public sealed class PaymentFailedException(string code, string message) : AppException(code, message);
