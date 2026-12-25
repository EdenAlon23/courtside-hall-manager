using System.Text.RegularExpressions;

namespace Courtside.Services.Validation;

/// <summary>
/// Normalizes Israeli phone numbers to E.164 (+9725XXXXXXXX). Accepts "050-123-4567", "0501234567", "+972501234567".
/// Kept dependency-free on purpose; libphonenumber can replace it if the product goes international.
/// </summary>
public static partial class PhoneNumbers
{
    public static string? NormalizeIsraeli(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var digits = NonDigits().Replace(input, string.Empty);
        if (digits.StartsWith("972", StringComparison.Ordinal))
        {
            digits = digits[3..];
        }
        else if (digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        // Israeli numbers without the trunk prefix: mobile 9 digits (5X...), landline 8 digits.
        return digits.Length is 8 or 9 && digits[0] != '0' ? $"+972{digits}" : null;
    }

    /// <summary>
    /// Masks an E.164 number the same way as the message delivery report: "+97250***4567", enough to identify the
    /// number without exposing it in full. Short or null input is returned unchanged.
    /// </summary>
    public static string? Mask(string? e164) => e164 is { Length: > 7 } d ? $"{d[..6]}***{d[^4..]}" : e164;

    // Not \D: that keeps other scripts' digits (Arabic-Indic, full-width), which must never reach an E.164 number.
    [GeneratedRegex("[^0-9]")]
    private static partial Regex NonDigits();
}
