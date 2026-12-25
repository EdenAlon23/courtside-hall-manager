using System.Globalization;
using System.Text;

using Courtside.Services.Validation;

namespace Courtside.Services.Teams;

/// <summary>The roster columns the importer understands (C3). Unknown columns are ignored.</summary>
public enum RosterImportColumn
{
    FullName,
    Phone,
    JerseyNumber,
    Email,
    BirthDate,
    GuardianName,
    GuardianPhone,
}

/// <summary>One data row read from the file, cells trimmed, before field validation. <see cref="Line"/> is where the row starts.</summary>
public sealed record RosterImportRawRow(
    int Line,
    string FullName,
    string Phone,
    string? JerseyNumber,
    string? Email,
    string? BirthDate,
    string? GuardianName,
    string? GuardianPhone);

/// <summary>Either a file-level problem (errors keyed "file") or the rows read from it. No I/O: bytes in, data out.</summary>
public sealed class RosterImportParseResult
{
    public IReadOnlyDictionary<string, string[]> FileErrors { get; }
    public IReadOnlyList<RosterImportRawRow> Rows { get; }

    private RosterImportParseResult(IReadOnlyDictionary<string, string[]> fileErrors, IReadOnlyList<RosterImportRawRow> rows)
    {
        FileErrors = fileErrors;
        Rows = rows;
    }

    public bool IsValid => FileErrors.Count == 0;

    public static RosterImportParseResult Failed(params string[] messages) =>
        new(new Dictionary<string, string[]> { ["file"] = messages }, []);

    public static RosterImportParseResult Success(IReadOnlyList<RosterImportRawRow> rows) =>
        new(new Dictionary<string, string[]>(), rows);
}

/// <summary>
/// Reads and validates the roster CSV (C3): UTF-8 with or without a BOM, comma or semicolon separated, RFC 4180
/// quoting, Hebrew or English headers. Pure functions only, so every rule (delimiter, quoting, header mapping,
/// row limits, duplicates) is unit-tested without a database.
/// </summary>
public static class RosterImportParser
{
    public const int MaxFileBytes = 64 * 1024;
    public const int MaxRows = 100;

    private static readonly Dictionary<string, RosterImportColumn> ColumnNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["שם מלא"] = RosterImportColumn.FullName,
        ["full name"] = RosterImportColumn.FullName,
        ["טלפון"] = RosterImportColumn.Phone,
        ["phone"] = RosterImportColumn.Phone,
        ["מספר חולצה"] = RosterImportColumn.JerseyNumber,
        ["jersey number"] = RosterImportColumn.JerseyNumber,
        ["אימייל"] = RosterImportColumn.Email,
        ["email"] = RosterImportColumn.Email,
        ["תאריך לידה"] = RosterImportColumn.BirthDate,
        ["birth date"] = RosterImportColumn.BirthDate,
        ["שם הורה"] = RosterImportColumn.GuardianName,
        ["guardian name"] = RosterImportColumn.GuardianName,
        ["טלפון הורה"] = RosterImportColumn.GuardianPhone,
        ["guardian phone"] = RosterImportColumn.GuardianPhone,
    };

    private static readonly string[] BirthDateFormats = ["dd/MM/yyyy", "yyyy-MM-dd"];

    public static RosterImportParseResult Parse(ReadOnlySpan<byte> fileBytes)
    {
        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(fileBytes);
        }
        catch (DecoderFallbackException)
        {
            return RosterImportParseResult.Failed(ServerText.Localize(ServerText.RosterImportFileNotUtf8));
        }

        if (text.Contains('\0', StringComparison.Ordinal))
        {
            // Not text: a binary file, or UTF-16 saved without a BOM. PostgreSQL could not store it either.
            return RosterImportParseResult.Failed(ServerText.Localize(ServerText.RosterImportFileNotUtf8));
        }

        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        var delimiter = DetectDelimiter(ExtractFirstLine(text));
        var records = Tokenize(text, delimiter);
        if (records.Count == 0)
        {
            return RosterImportParseResult.Failed(
                ServerText.Localize(ServerText.RosterImportFullNameColumnMissing),
                ServerText.Localize(ServerText.RosterImportPhoneColumnMissing));
        }

        var (columnIndex, headerErrors) = MapHeader(records[0].Fields);
        if (headerErrors.Count > 0)
        {
            return RosterImportParseResult.Failed([.. headerErrors]);
        }

        var rows = new List<RosterImportRawRow>();
        for (var r = 1; r < records.Count; r++)
        {
            var (line, fields) = records[r];
            if (Array.TrueForAll(fields, string.IsNullOrWhiteSpace))
            {
                continue; // a blank row does not count as a player row
            }

            string? Cell(RosterImportColumn column) =>
                columnIndex.TryGetValue(column, out var index) && index < fields.Length ? fields[index].Trim() : null;

            rows.Add(new RosterImportRawRow(
                line,
                Cell(RosterImportColumn.FullName) ?? string.Empty,
                Cell(RosterImportColumn.Phone) ?? string.Empty,
                NullIfEmpty(Cell(RosterImportColumn.JerseyNumber)),
                NullIfEmpty(Cell(RosterImportColumn.Email)),
                NullIfEmpty(Cell(RosterImportColumn.BirthDate)),
                NullIfEmpty(Cell(RosterImportColumn.GuardianName)),
                NullIfEmpty(Cell(RosterImportColumn.GuardianPhone))));
        }

        if (rows.Count == 0)
        {
            return RosterImportParseResult.Failed(ServerText.Localize(ServerText.RosterImportNoRows));
        }
        if (rows.Count > MaxRows)
        {
            return RosterImportParseResult.Failed(ServerText.Localize(ServerText.RosterImportTooManyRows));
        }

        return RosterImportParseResult.Success(rows);
    }

    /// <summary>Parses the birth date cell in either accepted format. An empty cell is not an error (the column is optional).</summary>
    public static bool TryParseBirthDate(string? raw, out DateOnly? date)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            date = null;
            return true;
        }
        if (DateOnly.TryParseExact(raw, BirthDateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            date = parsed;
            return true;
        }
        date = null;
        return false;
    }

    /// <summary>A jersey cell that is empty or not a whole number becomes null, per the contract: no error, just no number.</summary>
    public static short? TryParseJerseyNumber(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && short.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>
    /// True when the cell is filled in but is not a whole number: a validation error on <c>jerseyNumber</c> (rule 2),
    /// not merely "no number" (an empty cell is not an error; see <see cref="TryParseJerseyNumber"/>).
    /// </summary>
    public static bool IsJerseyNumberInvalid(string? raw) =>
        !string.IsNullOrWhiteSpace(raw) && !short.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);

    /// <summary>Case- and whitespace-insensitive key for the "same name and phone" duplicate rule (C3 rule 4).</summary>
    public static string NormalizeName(string fullName) => fullName.Trim().ToUpperInvariant();

    private static (Dictionary<RosterImportColumn, int> Index, List<string> Errors) MapHeader(string[] header)
    {
        var index = new Dictionary<RosterImportColumn, int>();
        var counts = new Dictionary<RosterImportColumn, int>();
        for (var i = 0; i < header.Length; i++)
        {
            var key = header[i].Trim();
            if (key.Length == 0 || !ColumnNames.TryGetValue(key, out var column))
            {
                continue;
            }
            counts[column] = counts.GetValueOrDefault(column) + 1;
            index.TryAdd(column, i); // first occurrence wins for optional columns that repeat
        }

        var errors = new List<string>();
        if (counts.GetValueOrDefault(RosterImportColumn.FullName) != 1)
        {
            errors.Add(ServerText.Localize(ServerText.RosterImportFullNameColumnMissing));
        }
        if (counts.GetValueOrDefault(RosterImportColumn.Phone) != 1)
        {
            errors.Add(ServerText.Localize(ServerText.RosterImportPhoneColumnMissing));
        }
        return (index, errors);
    }

    /// <summary>
    /// The header decides the separator: whichever of comma/semicolon appears more often outside quotes. A quote only
    /// opens a quoted field when it is the first character of that field (RFC 4180); a bare quote elsewhere - such as
    /// the mid-word quote in a Hebrew title like <c>ד"ר</c> - is ordinary text, not the start of a quoted section.
    /// </summary>
    internal static char DetectDelimiter(string firstLine)
    {
        var commas = 0;
        var semicolons = 0;
        var inQuotes = false;
        var atFieldStart = true;
        for (var i = 0; i < firstLine.Length; i++)
        {
            var c = firstLine[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < firstLine.Length && firstLine[i + 1] == '"')
                    {
                        i++; // a doubled quote is a literal quote inside the field; still inside quotes
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                continue;
            }

            if (c == '"' && atFieldStart)
            {
                inQuotes = true;
                atFieldStart = false;
            }
            else if (c == ',')
            {
                commas++;
                atFieldStart = true;
            }
            else if (c == ';')
            {
                semicolons++;
                atFieldStart = true;
            }
            else
            {
                atFieldStart = false;
            }
        }
        return semicolons > commas ? ';' : ',';
    }

    /// <summary>
    /// The text up to (but not including) the first line break that is not inside a quoted field. Uses the same
    /// field-start-aware quote tracking as <see cref="DetectDelimiter"/> and <see cref="Tokenize"/>: a bare quote
    /// that is not the first character of its field never starts a quoted section, so it can never swallow the rest
    /// of the file into what looks like "the first line".
    /// </summary>
    internal static string ExtractFirstLine(string text)
    {
        var inQuotes = false;
        var atFieldStart = true;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                continue;
            }

            if (c == '"' && atFieldStart)
            {
                inQuotes = true;
                atFieldStart = false;
            }
            else if (c is '\n' or '\r')
            {
                return text[..i];
            }
            else
            {
                atFieldStart = c is ',' or ';';
            }
        }
        return text;
    }

    /// <summary>
    /// RFC 4180 tokenizer: quoted fields may hold the separator, line breaks and doubled quotes (""). A quote only
    /// opens a quoted field when it is the first character of that field (tracked by <c>atFieldStart</c>); a bare
    /// quote anywhere else - e.g. the mid-word quote in a Hebrew title like <c>ד"ר כהן</c> - is ordinary text.
    /// </summary>
    internal static List<(int Line, string[] Fields)> Tokenize(string text, char delimiter)
    {
        var records = new List<(int, string[])>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var atFieldStart = true;
        var line = 1;
        var recordStartLine = 1;
        var recordHasData = false;
        var i = 0;

        while (i < text.Length)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i += 2;
                        continue;
                    }
                    inQuotes = false;
                    i++;
                    continue;
                }
                if (c == '\n')
                {
                    line++;
                }
                field.Append(c);
                i++;
                continue;
            }

            if (c == '"' && atFieldStart)
            {
                inQuotes = true;
                atFieldStart = false;
                recordHasData = true;
                i++;
            }
            else if (c == delimiter)
            {
                fields.Add(field.ToString());
                field.Clear();
                atFieldStart = true;
                recordHasData = true;
                i++;
            }
            else if (c == '\r')
            {
                i++; // the following '\n', if any, ends the record
            }
            else if (c == '\n')
            {
                fields.Add(field.ToString());
                records.Add((recordStartLine, [.. fields]));
                fields.Clear();
                field.Clear();
                atFieldStart = true;
                line++;
                recordStartLine = line;
                recordHasData = false;
                i++;
            }
            else
            {
                field.Append(c);
                atFieldStart = false;
                recordHasData = true;
                i++;
            }
        }

        if (recordHasData || field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add((recordStartLine, [.. fields]));
        }
        return records;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
