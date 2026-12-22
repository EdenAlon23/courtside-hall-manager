using System.Globalization;
using System.Text;

using Courtside.Services.Teams;

namespace Courtside.Services.Tests;

/// <summary>
/// Pure parsing rules for the roster CSV import (C3): delimiter detection, RFC 4180 quoting (including the bug
/// where a bare mid-field quote in Hebrew text was wrongly treated as opening a quoted section), header mapping,
/// blank-row skipping, line numbering, BOM handling, and the per-cell helpers used by the service.
/// </summary>
public sealed class RosterImportParserTests
{
    private static byte[] Utf8(string text, bool withBom = false) =>
        withBom ? [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)] : Encoding.UTF8.GetBytes(text);

    [Fact]
    public void Parse_ReadsEnglishHeader_CommaSeparated()
    {
        var result = RosterImportParser.Parse(Utf8("full name,phone\nNoa Cohen,0501234567\n"));

        Assert.True(result.IsValid);
        var row = Assert.Single(result.Rows);
        Assert.Equal(2, row.Line);
        Assert.Equal("Noa Cohen", row.FullName);
        Assert.Equal("0501234567", row.Phone);
    }

    [Fact]
    public void Parse_ReadsHebrewHeader_AndIgnoresUnknownColumns()
    {
        var csv = "שם מלא,טלפון,עמודה לא ידועה,מספר חולצה\nנועה כהן,0501234567,זבל,7\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        var row = Assert.Single(result.Rows);
        Assert.Equal("נועה כהן", row.FullName);
        Assert.Equal("7", row.JerseyNumber);
    }

    [Fact]
    public void Parse_HeaderIsCaseAndOuterSpaceInsensitive()
    {
        var result = RosterImportParser.Parse(Utf8("  FULL NAME  , Phone \nDan Levi,0541112233\n"));

        Assert.True(result.IsValid);
        Assert.Single(result.Rows);
    }

    [Fact]
    public void Parse_UsesSemicolon_WhenHeaderUsesSemicolons()
    {
        // The field itself has a comma; since ';' is the delimiter, that comma must stay part of the field.
        var csv = "full name;phone;guardian name\n\"Cohen, Dan\";0501234567;Mom\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        var row = Assert.Single(result.Rows);
        Assert.Equal("Cohen, Dan", row.FullName);
        Assert.Equal("Mom", row.GuardianName);
    }

    [Fact]
    public void Parse_QuotedField_HoldsSeparatorNewlineAndDoubledQuote()
    {
        var csv = "full name,phone,guardian name\n\"Levi, Dan\",0501234567,\"She said \"\"hi\"\"\nsecond line\"\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        var row = Assert.Single(result.Rows);
        Assert.Equal("Levi, Dan", row.FullName);
        Assert.Equal("She said \"hi\"\nsecond line", row.GuardianName);
    }

    [Fact]
    public void Parse_BareMidFieldQuote_IsKeptAsOrdinaryText_NotAQuotedSection()
    {
        // Regression: a quote is only the start of a quoted field when it is the field's first character.
        var csv = "full name,phone\n\u05d3\"\u05e8 \u05db\u05d4\u05df,0501234567\n\u05e9\u05e0\u05d9 \u05dc\u05d5\u05d9,0541112233\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("\u05d3\"\u05e8 \u05db\u05d4\u05df", result.Rows[0].FullName);
        Assert.Equal(2, result.Rows[0].Line);
        // The stray quote must not swallow the rest of the file into one giant quoted field.
        Assert.Equal("\u05e9\u05e0\u05d9 \u05dc\u05d5\u05d9", result.Rows[1].FullName);
        Assert.Equal(3, result.Rows[1].Line);
    }

    [Fact]
    public void Parse_SkipsBlankRows_AndKeepsCorrectLineNumbers()
    {
        var csv = "full name,phone\nDan Levi,0501234567\n,,\nNoa Cohen,0541112233\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(2, result.Rows[0].Line);
        Assert.Equal(4, result.Rows[1].Line); // line 3 (all-blank) is skipped but still counted for numbering
    }

    [Fact]
    public void Parse_CrlfLineEndings_ParsesRowsWithCorrectLineNumbers()
    {
        // Windows/Excel-style CRLF line endings: the stray '\r' before each '\n' must not shift or double-count
        // line numbers, and must not leak into field values.
        var csv = "full name,phone\r\nDan Levi,0501234567\r\nNoa Cohen,0541112233\r\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(2, result.Rows[0].Line);
        Assert.Equal("Dan Levi", result.Rows[0].FullName);
        Assert.Equal("0501234567", result.Rows[0].Phone);
        Assert.Equal(3, result.Rows[1].Line);
        Assert.Equal("Noa Cohen", result.Rows[1].FullName);
    }

    [Fact]
    public void Parse_CrlfLineEndings_BlankRowStillCountsForLineNumbering()
    {
        var csv = "full name,phone\r\nDan Levi,0501234567\r\n,\r\nNoa Cohen,0541112233\r\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal(2, result.Rows[0].Line);
        Assert.Equal(4, result.Rows[1].Line); // line 3 (blank) is skipped but still counted
    }

    [Fact]
    public void Parse_CrlfLineEndings_QuotedFieldKeepsEmbeddedNewline()
    {
        var csv = "full name,phone,guardian name\r\n\"Levi, Dan\",0501234567,\"line one\nline two\"\r\nNoa Cohen,0541112233,\r\n";
        var result = RosterImportParser.Parse(Utf8(csv));

        Assert.True(result.IsValid);
        Assert.Equal(2, result.Rows.Count);
        Assert.Equal("line one\nline two", result.Rows[0].GuardianName);
        Assert.Equal(2, result.Rows[0].Line);
        Assert.Equal(4, result.Rows[1].Line); // the embedded newline inside the quoted field must count as one line
    }

    [Fact]
    public void Parse_StripsBom_AndParsesNormally()
    {
        var result = RosterImportParser.Parse(Utf8("full name,phone\nDan Levi,0501234567\n", withBom: true));

        Assert.True(result.IsValid);
        Assert.Single(result.Rows);
    }

    [Fact]
    public void Parse_NotUtf8_ReturnsFileError()
    {
        byte[] invalid = [0xFF, 0xFE, 0x00, 0x41];

        var result = RosterImportParser.Parse(invalid);

        Assert.False(result.IsValid);
        Assert.Contains("file", result.FileErrors.Keys);
    }

    [Fact]
    public void Parse_NoPlayerRows_ReturnsFileError()
    {
        var result = RosterImportParser.Parse(Utf8("full name,phone\n"));

        Assert.False(result.IsValid);
        Assert.Contains("file", result.FileErrors.Keys);
    }

    [Fact]
    public void Parse_OverOneHundredRows_ReturnsFileError()
    {
        var sb = new StringBuilder("full name,phone\n");
        for (var i = 0; i < 101; i++)
        {
            sb.Append("Player ").Append(i).Append(",05012340").Append(i.ToString("D2", CultureInfo.InvariantCulture)).Append('\n');
        }

        var result = RosterImportParser.Parse(Utf8(sb.ToString()));

        Assert.False(result.IsValid);
        Assert.Contains("file", result.FileErrors.Keys);
    }

    [Theory]
    [InlineData("phone\n")] // full name column missing
    [InlineData("full name\n")] // phone column missing
    [InlineData("full name,full name,phone\n")] // full name duplicated
    public void Parse_MissingOrDuplicateRequiredColumn_ReturnsFileError(string header)
    {
        var result = RosterImportParser.Parse(Utf8(header + "x,0501234567\n"));

        Assert.False(result.IsValid);
        Assert.Contains("file", result.FileErrors.Keys);
    }

    [Theory]
    [InlineData("ddd", "ddd")] // the raw cell reaches the service untouched; validating it happens downstream
    [InlineData("", null)]
    [InlineData("7", "7")]
    public void Parse_JerseyNumberCell_PassedThroughRaw(string cell, string? expected)
    {
        var result = RosterImportParser.Parse(Utf8($"full name,phone,jersey number\nDan,0501234567,{cell}\n"));

        Assert.True(result.IsValid);
        Assert.Equal(expected, result.Rows[0].JerseyNumber);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("7", false)]
    [InlineData("-3", false)]
    [InlineData("ddd", true)]
    [InlineData("7.5", true)]
    [InlineData("7a", true)]
    public void IsJerseyNumberInvalid_OnlyFlagsFilledInNonNumericCells(string? raw, bool expectedInvalid)
    {
        Assert.Equal(expectedInvalid, RosterImportParser.IsJerseyNumberInvalid(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ddd")]
    public void TryParseJerseyNumber_EmptyOrNonNumeric_ReturnsNull(string? raw)
    {
        Assert.Null(RosterImportParser.TryParseJerseyNumber(raw));
    }

    [Fact]
    public void TryParseJerseyNumber_WholeNumber_Parses()
    {
        Assert.Equal((short)7, RosterImportParser.TryParseJerseyNumber("7"));
    }

    [Theory]
    [InlineData("25/12/2015", 2015, 12, 25)]
    [InlineData("2015-12-25", 2015, 12, 25)]
    public void TryParseBirthDate_AcceptsBothFormats(string raw, int year, int month, int day)
    {
        Assert.True(RosterImportParser.TryParseBirthDate(raw, out var date));
        Assert.Equal(new DateOnly(year, month, day), date);
    }

    [Fact]
    public void TryParseBirthDate_EmptyCell_IsNotAnError()
    {
        Assert.True(RosterImportParser.TryParseBirthDate(null, out var date));
        Assert.Null(date);
    }

    [Fact]
    public void TryParseBirthDate_BadFormat_Fails()
    {
        Assert.False(RosterImportParser.TryParseBirthDate("12.25.2015", out var date));
        Assert.Null(date);
    }

    [Fact]
    public void NormalizeName_TrimsAndUppercases()
    {
        Assert.Equal(RosterImportParser.NormalizeName(" dan levi "), RosterImportParser.NormalizeName("Dan Levi"));
    }

    [Theory]
    [InlineData("a,b,c", ',')]
    [InlineData("a;b;c", ';')]
    [InlineData("a;b,c;d", ';')] // more semicolons than commas outside quotes
    public void DetectDelimiter_PicksWhicheverIsMoreCommonOutsideQuotes(string header, char expected)
    {
        Assert.Equal(expected, RosterImportParser.DetectDelimiter(header));
    }

    [Fact]
    public void DetectDelimiter_IgnoresSeparatorsInsideProperlyQuotedFields()
    {
        Assert.Equal(';', RosterImportParser.DetectDelimiter("\"a,b,c\";d;e"));
    }

    [Fact]
    public void DetectDelimiter_BareMidFieldQuote_DoesNotHideLaterSeparators()
    {
        // ד"ר,טלפון -> the bare quote must not swallow the real comma separator into a quoted field.
        Assert.Equal(',', RosterImportParser.DetectDelimiter("\u05d3\"\u05e8,\u05d8\u05dc\u05e4\u05d5\u05df"));
    }

    [Fact]
    public void ExtractFirstLine_StopsAtFirstUnquotedNewline()
    {
        Assert.Equal("full name,phone", RosterImportParser.ExtractFirstLine("full name,phone\nDan,050\n"));
    }

    [Fact]
    public void ExtractFirstLine_BareMidFieldQuote_DoesNotSwallowTheRestOfTheFile()
    {
        var text = "\u05d3\"\u05e8,phone\nDan,050\n";

        Assert.Equal("\u05d3\"\u05e8,phone", RosterImportParser.ExtractFirstLine(text));
    }

    [Fact]
    public void ExtractFirstLine_NewlineInsideAProperlyQuotedField_IsNotALineBreak()
    {
        // The newline inside the quoted first field is not a line break; the first real line ends after "phone".
        var text = "\"a\nb\",phone\nmore\n";

        Assert.Equal("\"a\nb\",phone", RosterImportParser.ExtractFirstLine(text));
    }
}
