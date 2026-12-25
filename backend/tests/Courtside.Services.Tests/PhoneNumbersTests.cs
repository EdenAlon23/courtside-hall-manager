using Courtside.Services.Validation;

namespace Courtside.Services.Tests;

public sealed class PhoneNumbersTests
{
    [Theory]
    [InlineData("050-123-4567", "+972501234567")]
    [InlineData("0501234567", "+972501234567")]
    [InlineData("+972 50 123 4567", "+972501234567")]
    [InlineData("03-6123456", "+97236123456")]
    [InlineData("501234567", "+972501234567")] // Excel drops the leading zero when a phone column is numeric (C3)
    public void NormalizeIsraeli_ValidNumbers(string input, string expected)
    {
        Assert.Equal(expected, PhoneNumbers.NormalizeIsraeli(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("050-123-45678-9")]
    [InlineData("abc")]
    [InlineData("٥٠١٢٣٤٥٦٧")] // Arabic-Indic digits: used to be stored as they are, and no SMS could reach them
    public void NormalizeIsraeli_InvalidNumbers_ReturnNull(string input)
    {
        Assert.Null(PhoneNumbers.NormalizeIsraeli(input));
    }
}
