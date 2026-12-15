namespace Courtside.Core.Exceptions;

/// <summary>Base type for expected business failures. The API maps each subtype to an HTTP status.</summary>
public abstract class DomainException(string message) : Exception(message);

public sealed class NotFoundException(string entity, object key)
    : DomainException($"{entity} '{key}' was not found.");

public sealed class ConflictException(string message) : DomainException(message);

/// <summary>Bad credentials, expired/invalid refresh token. Message is deliberately generic.</summary>
public sealed class AuthenticationFailedException(string message = "Invalid credentials.") : DomainException(message);

public sealed class AccountLockedException(DateTimeOffset until)
    : DomainException("Account is temporarily locked.")
{
    public DateTimeOffset Until { get; } = until;
}

public sealed class ForbiddenException(string message = "You do not have access to this resource.") : DomainException(message);

public sealed class RequestValidationException(IReadOnlyDictionary<string, string[]> errors)
    : DomainException("One or more validation errors occurred.")
{
    public IReadOnlyDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>
/// The requested time overlaps an active booking (BR-01). Raised both by the friendly pre-check and when the
/// database exclusion constraint rejects a concurrent insert, so clients always get the same 409 shape.
/// </summary>
public sealed class BookingConflictException(
    IReadOnlyList<Dtos.BusyRangeDto> conflicts,
    IReadOnlyList<Dtos.BookingAlternativeDto> alternatives)
    : DomainException("The court is already booked at the selected time.")
{
    public IReadOnlyList<Dtos.BusyRangeDto> Conflicts { get; } = conflicts;
    public IReadOnlyList<Dtos.BookingAlternativeDto> Alternatives { get; } = alternatives;
}

/// <summary>Someone else changed the row since it was read (optimistic concurrency on xmin).</summary>
public sealed class ConcurrencyConflictException()
    : DomainException("The booking was changed by someone else. Reload and try again.");

/// <summary>The AI provider is not configured, timed out or failed. The UI falls back to the regular form (503).</summary>
public sealed class AiUnavailableException(string message = "The AI assistant is not available right now.") : DomainException(message);

/// <summary>The daily AI quota for this user is used up (429).</summary>
public sealed class AiQuotaExceededException(int limit)
    : DomainException($"Daily AI limit of {limit} requests reached.")
{
    public int Limit { get; } = limit;
}
