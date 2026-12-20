using EVCharge.Core.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EVCharge.Infrastructure.Auth;

internal static class IdentityCheck
{
    /// <summary>Turns a failed Identity result into a validation error, filed under <paramref name="field"/>.</summary>
    public static void ThrowIfFailed(IdentityResult result, string field = "")
    {
        if (result.Succeeded)
        {
            return;
        }

        if (result.Errors.Any(e => e.Code is nameof(IdentityErrorDescriber.DuplicateEmail)
                or nameof(IdentityErrorDescriber.DuplicateUserName)))
        {
            throw new ConflictException("email_taken", "Bu e-posta adresiyle kayıtlı bir hesap var.");
        }

        var messages = result.Errors.Select(e => e.Description).Distinct().ToArray();
        throw new ValidationFailedException(
            "identity_error",
            messages[0],
            new Dictionary<string, string[]> { [field] = messages });
    }

    public static bool IsUniqueViolation(this DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
