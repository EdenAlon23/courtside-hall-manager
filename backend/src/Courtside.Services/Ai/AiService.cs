using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Core.Exceptions;
using Courtside.Services.Bookings;
using Courtside.Services.Teams;
using Courtside.Services.Validation;

using FluentValidation;

using Microsoft.Extensions.Options;

namespace Courtside.Services.Ai;

public interface IAiService
{
    Task<BookingProposalDto> ParseBookingAsync(CurrentUser user, ParseBookingRequest request, CancellationToken ct);
    Task<MessageDraftDto> DraftMessageAsync(CurrentUser user, DraftMessageRequest request, CancellationToken ct);
    Task<AiQuotaDto> GetQuotaAsync(CurrentUser user, CancellationToken ct);
}

/// <summary>
/// The AI assistant's business rules (spec 03 §4.4). The model only suggests: every id, date and time it returns is
/// validated again here, availability is checked with the same rules as a real booking, and nothing is written
/// except the usage log row. Saving a booking still goes through POST /bookings after the user confirms (BR-08).
/// </summary>
internal sealed class AiService(
    IAiAssistant assistant,
    IBookingService bookingService,
    ICourtRepository courts,
    ITeamRepository teams,
    IHallSettingsRepository hallSettings,
    IAiUsageRepository usage,
    IUnitOfWork unitOfWork,
    IClock clock,
    IOptions<AiOptions> options,
    IValidator<ParseBookingRequest> parseValidator,
    IValidator<DraftMessageRequest> draftValidator) : IAiService
{
    private int Limit => options.Value.DailyLimitPerUser;

    private bool IsLiveModel => assistant.ProviderName.StartsWith("claude", StringComparison.Ordinal);

    public async Task<BookingProposalDto> ParseBookingAsync(CurrentUser user, ParseBookingRequest request, CancellationToken ct)
    {
        EnsureStaff(user);
        await parseValidator.EnsureValidAsync(request, ct);
        var used = await EnsureQuotaAsync(user, ct);

        var settings = await hallSettings.GetAsync(ct);
        var activeCourts = await courts.ListAsync(includeInactive: false, ct);
        var myTeams = await teams.ListActiveAsync(user.IsAdmin ? null : user.UserId, ct);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.UtcNow, clock.HallTimeZone).DateTime);
        var context = new BookingIntentContext(
            today,
            today.DayOfWeek,
            settings.OpenTime,
            settings.CloseTime,
            settings.SlotMinutes,
            [.. activeCourts.Select(c => new AiChoice(c.Id, c.Name))],
            [.. myTeams.Select(t => new AiChoice(t.Id, t.Name))]);

        var result = await CallAsync(user, AiFeature.NlBooking, () => assistant.ExtractBookingAsync(context, request.Text.Trim(), ct), ct);
        var quota = new AiQuotaDto(used + 1, Limit, IsLiveModel);
        var intent = Sanitize(result.Value, context);

        var missing = MissingFields(intent);
        if (missing.Count > 0)
        {
            var question = intent.ClarificationQuestion ?? (ServerText.IsHebrew
                ? $"חסר לי: {string.Join(", ", missing)}. אפשר לפרט?"
                : $"I still need the {string.Join(", ", missing)}. Could you add it?");
            return ToProposal(intent, isComplete: false, question, preview: null, [], quota);
        }

        var startLocal = intent.Date!.Value.ToDateTime(intent.StartTime!.Value);
        try
        {
            // "Half court" without a side: try half A, and take half B instead when only B is free at that time.
            var court = activeCourts.First(c => c.Id == intent.CourtId);
            var area = intent.HalfCourt && court.AllowsHalfBooking ? CourtArea.HalfA : CourtArea.Full;
            var bookingRequest = new CreateBookingRequest(intent.CourtId!.Value, intent.TeamId, startLocal, intent.DurationMinutes!.Value, null, Area: area);
            var preview = await bookingService.PreviewAsync(user, bookingRequest, ct);
            if (area == CourtArea.HalfA && !preview.IsAvailable)
            {
                var otherHalf = await bookingService.PreviewAsync(user, bookingRequest with { Area = CourtArea.HalfB }, ct);
                if (otherHalf.IsAvailable)
                {
                    preview = otherHalf;
                }
            }
            return ToProposal(intent, isComplete: true, intent.ClarificationQuestion, preview, [], quota);
        }
        catch (RequestValidationException ex)
        {
            // The sentence was understood but breaks a hall rule (closed hours, past time, grid): say why instead of failing.
            return ToProposal(intent, isComplete: false, intent.ClarificationQuestion, preview: null, [.. ex.Errors.Values.SelectMany(v => v)], quota);
        }
    }

    public async Task<MessageDraftDto> DraftMessageAsync(CurrentUser user, DraftMessageRequest request, CancellationToken ct)
    {
        EnsureStaff(user);
        await draftValidator.EnsureValidAsync(request, ct);

        string? teamName = null;
        if (request.TeamId is { } teamId)
        {
            var team = await teams.GetByIdAsync(teamId, ct);
            if (team is null || !user.CanManage(team))
            {
                throw new NotFoundException(nameof(Team), teamId);
            }
            teamName = team.Name;
        }

        var used = await EnsureQuotaAsync(user, ct);
        var result = await CallAsync(
            user, AiFeature.MessageDraft, () => assistant.DraftMessageAsync(new MessageDraftContext(teamName, request.Intent.Trim(), request.Tone), ct), ct);

        var body = result.Value.Body.Trim();
        if (body.Length == 0)
        {
            throw new AiUnavailableException("The assistant returned an empty draft.");
        }
        var subject = string.IsNullOrWhiteSpace(result.Value.Subject) ? null : Truncate(result.Value.Subject.Trim(), 120);
        return new MessageDraftDto(subject, Truncate(body, 1000), new AiQuotaDto(used + 1, Limit, IsLiveModel));
    }

    public async Task<AiQuotaDto> GetQuotaAsync(CurrentUser user, CancellationToken ct) =>
        new(await usage.CountSinceAsync(user.UserId, StartOfHallDayUtc(), ct), Limit, IsLiveModel);

    private static void EnsureStaff(CurrentUser user)
    {
        if (user.Role == UserRole.Player)
        {
            throw new ForbiddenException();
        }
    }

    /// <summary>30 requests per user per hall-local day (spec 03 §4.4). Counted before the call so a burst cannot overshoot by much.</summary>
    private async Task<int> EnsureQuotaAsync(CurrentUser user, CancellationToken ct)
    {
        var used = await usage.CountSinceAsync(user.UserId, StartOfHallDayUtc(), ct);
        if (used >= Limit)
        {
            throw new AiQuotaExceededException(Limit);
        }
        return used;
    }

    private DateTimeOffset StartOfHallDayUtc()
    {
        var local = TimeZoneInfo.ConvertTime(clock.UtcNow, clock.HallTimeZone);
        var midnight = new DateTimeOffset(local.Date, local.Offset);
        return midnight.ToUniversalTime();
    }

    /// <summary>Logs every attempt (failed ones too, so a broken provider cannot be retried without limit).</summary>
    private async Task<AiResult<T>> CallAsync<T>(CurrentUser user, AiFeature feature, Func<Task<AiResult<T>>> call, CancellationToken ct)
    {
        var log = new AiUsageLog
        {
            Id = Guid.CreateVersion7(),
            UserId = user.UserId,
            Feature = feature,
            Provider = assistant.ProviderName,
            CreatedAt = clock.UtcNow,
        };
        try
        {
            var result = await call();
            log.Success = true;
            log.InputTokens = result.InputTokens;
            log.OutputTokens = result.OutputTokens;
            return result;
        }
        finally
        {
            usage.Add(log);
            await unitOfWork.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>Drops anything the model was not allowed to pick (ids outside the lists, impossible durations).</summary>
    private static BookingIntent Sanitize(BookingIntent intent, BookingIntentContext context)
    {
        var courtId = intent.CourtId is { } c && context.Courts.Any(x => x.Id == c) ? c : (Guid?)null;
        var teamId = intent.TeamId is { } t && context.Teams.Any(x => x.Id == t) ? t : (Guid?)null;
        var duration = intent.DurationMinutes is > 0 and <= 480 ? intent.DurationMinutes : null;
        var date = intent.Date is { } d && d >= context.TodayLocal && d <= context.TodayLocal.AddDays(180) ? d : (DateOnly?)null;
        return intent with
        {
            CourtId = courtId,
            TeamId = teamId,
            DurationMinutes = duration,
            Date = date,
            Confidence = Math.Clamp(intent.Confidence, 0, 1),
            ClarificationQuestion = string.IsNullOrWhiteSpace(intent.ClarificationQuestion) ? null : Truncate(intent.ClarificationQuestion.Trim(), 200),
        };
    }

    private static List<string> MissingFields(BookingIntent intent)
    {
        var missing = new List<string>();
        if (intent.CourtId is null) missing.Add(ServerText.Localize("court"));
        if (intent.Date is null) missing.Add(ServerText.Localize("date"));
        if (intent.StartTime is null) missing.Add(ServerText.Localize("start time"));
        if (intent.DurationMinutes is null) missing.Add(ServerText.Localize("duration"));
        return missing;
    }

    private static BookingProposalDto ToProposal(
        BookingIntent intent, bool isComplete, string? question, BookingPreviewDto? preview, IReadOnlyList<string> issues, AiQuotaDto quota) =>
        new(
            isComplete,
            question,
            intent.CourtId,
            intent.TeamId,
            intent.Date,
            intent.StartTime?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
            intent.DurationMinutes,
            intent.Confidence,
            preview,
            issues,
            quota);

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}

internal sealed class ParseBookingRequestValidator : AbstractValidator<ParseBookingRequest>
{
    public ParseBookingRequestValidator() =>
        RuleFor(r => r.Text).NotEmpty().MinimumLength(3).MaximumLength(500);
}

internal sealed class DraftMessageRequestValidator : AbstractValidator<DraftMessageRequest>
{
    public DraftMessageRequestValidator()
    {
        RuleFor(r => r.Intent).NotEmpty().MinimumLength(3).MaximumLength(500);
        RuleFor(r => r.Tone).IsInEnum();
    }
}
