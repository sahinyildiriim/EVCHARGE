using System.ComponentModel.DataAnnotations;

namespace EVCharge.Core.Common;

/// <summary>
/// Turkish phone numbers: 10 digits after the +90 country code (or the leading 0), stored as
/// "+90 5xx xxx xx xx" whatever spacing the driver typed.
/// </summary>
public static class PhoneNumbers
{
    public const int NationalDigits = 10;
    public const string InvalidMessage = "Telefon numarası +90'dan sonra 10 haneli olmalı.";

    /// <summary>The number in the stored form, or null when it is empty or not a Turkish number.</summary>
    public static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(c => !char.IsDigit(c) && !" +()-".Contains(c)))
        {
            return null;
        }

        var digits = new string(value.Where(char.IsDigit).ToArray());
        if (value.TrimStart().StartsWith('+') || digits.Length == NationalDigits + 2)
        {
            if (!digits.StartsWith("90")) return null;
            digits = digits[2..];
        }
        else if (digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        if (digits.Length != NationalDigits || digits[0] == '0') return null;
        return $"+90 {digits[..3]} {digits[3..6]} {digits[6..8]} {digits[8..]}";
    }
}

/// <summary>Optional Turkish phone number; see <see cref="PhoneNumbers"/>.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class TurkishPhoneAttribute : ValidationAttribute
{
    public TurkishPhoneAttribute() : base(PhoneNumbers.InvalidMessage) { }

    public override bool IsValid(object? value) =>
        value is null
        || value is string text && (string.IsNullOrWhiteSpace(text) || PhoneNumbers.Normalize(text) is not null);
}
