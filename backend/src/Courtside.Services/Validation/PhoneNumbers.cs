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

    [GeneratedRegex(@"\D")]
    private static partial Regex NonDigits();
}
