using System.Reflection;

using Courtside.Core.Abstractions;
using Courtside.Core.Abstractions.Repositories;
using Courtside.Core.Dtos;
using Courtside.Core.Entities;
using Courtside.Core.Enums;
using Courtside.Services.Ai;
using Courtside.Services.Bookings;

using Microsoft.Extensions.Options;

namespace Courtside.Services.Tests.Ai;

/// <summary>A weekday that is today, with a time that has passed, means next week. Runs the whole service with a fixed clock.</summary>
public sealed class PassedWeekdayTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 30);
    private static readonly Court TheCourt = new() { Id = Guid.NewGuid(), Name = "מגרש 1" };

    private sealed class FixedClock(DateTime hallLocal) : IClock
    {
        public TimeZoneInfo HallTimeZone { get; } = TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem");
        public DateTimeOffset UtcNow => BookingRules.TryToUtc(hallLocal, HallTimeZone)!.Value;
    }

    /// <summary>Stands in for Claude, which also resolves "Wednesday" to today and does not know what time it is.</summary>
    private sealed class ModelThatSaysToday(TimeOnly start) : IAiAssistant
    {
        public string ProviderName => "claude:test";

        public Task<AiResult<BookingIntent>> ExtractBookingAsync(BookingIntentContext context, string text, CancellationToken ct) =>
            Task.FromResult(new AiResult<BookingIntent>(new BookingIntent(TheCourt.Id, null, context.TodayLocal, start, 60, 1, null), 1, 1));

        public Task<AiResult<MessageDraft>> DraftMessageAsync(MessageDraftContext context, CancellationToken ct) => throw new NotSupportedException();
    }

    /// <summary>An interface stub: answers the named methods, completes void tasks, and fails on anything unexpected.</summary>
    public class Stub : DispatchProxy
    {
        private Dictionary<string, Func<object?[], object?>> _answers = [];

        public static T Of<T>(params (string Method, Func<object?[], object?> Answer)[] answers)
            where T : class
        {
            var proxy = Create<T, Stub>();
            ((Stub)(object)proxy)._answers = answers.ToDictionary(a => a.Method, a => a.Answer);
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            _answers.TryGetValue(targetMethod!.Name, out var answer) ? answer(args ?? []) : throw new NotSupportedException(targetMethod.Name);
    }

    private static async Task<DateOnly?> ParsedDateAsync(IAiAssistant assistant, string text, DateTime nowLocal)
    {
        var preview = Stub.Of<IBookingService>((nameof(IBookingService.PreviewAsync), args =>
        {
            var r = (CreateBookingRequest)args[1]!;
            return Task.FromResult(new BookingPreviewDto(
                r.CourtId, TheCourt.Name, r.Area, null, null, r.StartLocal, r.StartLocal.AddMinutes(r.DurationMinutes), r.DurationMinutes, 1m,
                BookingStatus.Confirmed, true, []));
        }
        ));
        var service = new AiService(
            assistant,
            preview,
            Stub.Of<ICourtRepository>((nameof(ICourtRepository.ListAsync), _ => Task.FromResult<IReadOnlyList<Court>>([TheCourt]))),
            Stub.Of<ITeamRepository>((nameof(ITeamRepository.ListActiveAsync), _ => Task.FromResult<IReadOnlyList<Team>>([]))),
            Stub.Of<IHallSettingsRepository>((nameof(IHallSettingsRepository.GetAsync), _ => Task.FromResult(new HallSettings { Name = "Test" }))),
            Stub.Of<IAiUsageRepository>((nameof(IAiUsageRepository.CountSinceAsync), _ => Task.FromResult(0)), (nameof(IAiUsageRepository.Add), _ => null)),
            Stub.Of<IUnitOfWork>((nameof(IUnitOfWork.SaveChangesAsync), _ => Task.CompletedTask)),
            new FixedClock(nowLocal),
            Options.Create(new AiOptions()),
            new ParseBookingRequestValidator(),
            new DraftMessageRequestValidator());

        var proposal = await service.ParseBookingAsync(new CurrentUser(Guid.NewGuid(), UserRole.Coach), new ParseBookingRequest(text), CancellationToken.None);
        return proposal.Preview is { } p ? DateOnly.FromDateTime(p.StartLocal) : null;
    }

    public static TheoryData<string, int, int> Sentences => new()
    {
        // text, hour it is written on that Wednesday, days until the expected date
        { "מגרש 1 ביום רביעי ב-8:00 לשעה", 12, 7 },
        { "מגרש 1 ברביעי ב-8:00 לשעה", 12, 7 },
        { "מגרש 1 יום ד' ב-8:00 לשעה", 12, 7 },
        { "מגרש 1 יום ד׳ ב-8:00 לשעה", 12, 7 },
        { "מגרש 1 ביום רביעי ב-8:00 לשעה", 8, 7 }, // exactly now is too late as well
        { "מגרש 1 ביום רביעי ב-8:00 לשעה", 7, 0 }, // not yet passed
        { "מגרש 1 ברביעי ב-8:00 ל-1.5 שעות", 12, 7 }, // a length, not 1 May
        { "מגרש 1 היום ב-8:00 לשעה", 12, 0 },
        { "מגרש 1 היום, יום רביעי, ב-8:00 לשעה", 12, 0 },
        { "מגרש 1 ב-30/12 ב-8:00 לשעה", 12, 0 },
        { "מגרש 1 ביום רביעי 30.12 ב-8:00 לשעה", 12, 0 },
    };

    [Theory]
    [MemberData(nameof(Sentences))]
    public async Task BothProviders_ResolveThePassedWeekdayTheSameWay(string text, int nowHour, int expectedDays)
    {
        var now = Wednesday.ToDateTime(new TimeOnly(nowHour, 0));

        Assert.Equal(Wednesday.AddDays(expectedDays), await ParsedDateAsync(new RuleBasedAiAssistant(), text, now));
        Assert.Equal(Wednesday.AddDays(expectedDays), await ParsedDateAsync(new ModelThatSaysToday(new TimeOnly(8, 0)), text, now));
    }

    [Fact]
    public async Task ThisEvening_AlreadyPassed_StaysToday()
    {
        var now = Wednesday.ToDateTime(new TimeOnly(21, 0));

        Assert.Equal(Wednesday, await ParsedDateAsync(new RuleBasedAiAssistant(), "מגרש 1 ברביעי הערב ב-20:00 לשעה", now));
    }

    [Fact]
    public async Task Saturday_WithoutTheWordDay_AlsoMovesToNextWeek()
    {
        var saturday = new DateOnly(2027, 1, 2);

        Assert.Equal(saturday.AddDays(7), await ParsedDateAsync(new RuleBasedAiAssistant(), "מגרש 1 בשבת ב-10:00 לשעה", saturday.ToDateTime(new TimeOnly(15, 0))));
    }

    [Fact]
    public async Task ModelThatPicksTodayForAnotherWeekday_IsNotMoved()
    {
        // The model's date and the sentence disagree, so there is no "same weekday next week" to choose.
        Assert.Equal(Wednesday, await ParsedDateAsync(new ModelThatSaysToday(new TimeOnly(8, 0)), "מגרש 1 ביום חמישי ב-8:00 לשעה", Wednesday.ToDateTime(new TimeOnly(12, 0))));
    }

    [Theory]
    [InlineData("Court 1 on Wednesday at 8:00 for an hour", 7)]
    [InlineData("court 1 on WEDNESDAY at 8:00 for 1.5 hours", 7)]
    [InlineData("Court 1 today, Wednesday, at 8:00 for an hour", 0)]
    [InlineData("Court 1 Tonight (wednesday) at 8:00 for an hour", 0)]
    [InlineData("Court 1 on Wednesday, December 30, at 8:00 for an hour", 0)]
    [InlineData("Court 1 on Wednesday the 30th at 8:00 for an hour", 0)]
    [InlineData("Court 1 on Wednesday 2026-12-30 at 8:00 for an hour", 0)]
    [InlineData("מגרש 1 ביום רביעי 30 בדצמבר ב-8:00 לשעה", 0)]
    public async Task EnglishWeekday_AlsoMovesToNextWeek(string text, int expectedDays)
    {
        var date = await ParsedDateAsync(new ModelThatSaysToday(new TimeOnly(8, 0)), text, Wednesday.ToDateTime(new TimeOnly(12, 0)));

        Assert.Equal(Wednesday.AddDays(expectedDays), date);
    }

    [Theory]
    [InlineData("מגרש 1 ל-1.5 שעות ב-20:00", null)]
    [InlineData("מגרש 1 for 1.5 hours", null)]
    [InlineData("מגרש 1 ב-30.12 שעה 20:00", "2026-12-30")] // a date followed by "at the hour of"
    [InlineData("מגרש 1 ב-1.5 ב-20:00", "2027-05-01")]
    public async Task ANumberOfHours_IsNotADate(string text, string? expected)
    {
        var context = new BookingIntentContext(Wednesday, DayOfWeek.Wednesday, new TimeOnly(7, 0), new TimeOnly(23, 0), 30, [new(TheCourt.Id, TheCourt.Name)], []);

        var intent = await new RuleBasedAiAssistant().ExtractBookingAsync(context, text, CancellationToken.None);

        Assert.Equal(expected, intent.Value.Date?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
    }
}
