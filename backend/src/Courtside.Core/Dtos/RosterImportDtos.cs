namespace Courtside.Core.Dtos;

/// <summary>One field problem on an import row. <see cref="Field"/> is one of the roster fields (fullName, phone, ...).</summary>
public sealed record RosterImportRowErrorDto(string Field, string Message);

/// <summary>
/// One row of the uploaded file, in file order. <see cref="Phone"/> is normalized when it could be, otherwise
/// shown as written. <see cref="JerseyNumber"/> is null when the cell was empty or not a number.
/// </summary>
public sealed record RosterImportRowDto(
    int Line,
    string FullName,
    string Phone,
    short? JerseyNumber,
    IReadOnlyList<RosterImportRowErrorDto> Errors);

/// <summary>
/// The result of a roster CSV import, dry-run or real. When <see cref="DryRun"/> is false and every row is
/// valid, the players are saved and <see cref="Saved"/> is true; otherwise nothing is saved (all-or-nothing).
/// </summary>
public sealed record RosterImportResultDto(
    bool DryRun,
    bool Saved,
    int TotalRows,
    int ValidRows,
    int ImportedCount,
    IReadOnlyList<RosterImportRowDto> Rows);
