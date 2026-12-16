using Courtside.Core.Enums;

namespace Courtside.Core.Abstractions;

/// <summary>A court or team the model may choose from. Ids are opaque to the model; it can only pick from this list.</summary>
public sealed record AiChoice(Guid Id, string Name);

/// <summary>What the server tells the model before it reads the user's sentence (BR-08: minimal context, no personal data).</summary>
public sealed record BookingIntentContext(
    DateOnly TodayLocal,
    DayOfWeek TodayDayOfWeek,
    TimeOnly OpenTime,
    TimeOnly CloseTime,
    int SlotMinutes,
    IReadOnlyList<AiChoice> Courts,
    IReadOnlyList<AiChoice> Teams);

/// <summary>
/// The structured result of the <c>propose_booking</c> tool. Every field may be missing; the server validates
/// all of it again, so the model's output is a suggestion and never a command.
/// </summary>
public sealed record BookingIntent(
    Guid? CourtId,
    Guid? TeamId,
    DateOnly? Date,
    TimeOnly? StartTime,
    int? DurationMinutes,
    double Confidence,
    string? ClarificationQuestion,
    bool HalfCourt = false);

public sealed record MessageDraftContext(string? TeamName, string Intent, MessageTone Tone);

public sealed record MessageDraft(string? Subject, string Body);

/// <summary>Provider output plus token usage for the quota log.</summary>
public sealed record AiResult<T>(T Value, int InputTokens, int OutputTokens);

/// <summary>
/// The LLM behind the assistant (Claude in production, a rule-based stand-in for the demo and tests).
/// Implementations throw <see cref="Exceptions.AiUnavailableException"/> when they cannot answer.
/// </summary>
public interface IAiAssistant
{
    /// <summary>Short name stored in the usage log, e.g. "claude:claude-haiku-5-5" or "rules".</summary>
    string ProviderName { get; }

    Task<AiResult<BookingIntent>> ExtractBookingAsync(BookingIntentContext context, string text, CancellationToken ct);

    Task<AiResult<MessageDraft>> DraftMessageAsync(MessageDraftContext context, CancellationToken ct);
}
