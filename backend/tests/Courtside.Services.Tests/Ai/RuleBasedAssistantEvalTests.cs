using System.Globalization;

using Courtside.Core.Enums;
using Courtside.Services.Ai;

using Xunit.Abstractions;

namespace Courtside.Services.Tests.Ai;

public sealed class RuleBasedAssistantEvalTests(ITestOutputHelper output)
{
    private static readonly BookingEvalSet EvalSet = BookingEvalSet.Load(Path.Combine(AppContext.BaseDirectory, "Ai", "booking-eval-he.json"));

    /// <summary>The assistant answers in the request's UI language; the API's default (no Accept-Language) is Hebrew.</summary>
    private static void UseLanguage(string language) => CultureInfo.CurrentUICulture = new CultureInfo(language);

    [Fact]
    public async Task HebrewEvalSet_IsAtLeast80PercentFullyCorrect()
    {
        var assistant = new RuleBasedAiAssistant();
        var correct = 0;
        foreach (var testCase in EvalSet.Cases)
        {
            var result = await assistant.ExtractBookingAsync(EvalSet.Context, testCase.Text, CancellationToken.None);
            var diffs = BookingEvalSet.Compare(testCase, result.Value);
            if (diffs.Count == 0)
            {
                correct++;
            }
            else
            {
                output.WriteLine($"✗ {testCase.Text}: {string.Join("; ", diffs)}");
            }
        }

        output.WriteLine($"{correct}/{EvalSet.Cases.Count} fully correct");
        Assert.Equal(30, EvalSet.Cases.Count);
        Assert.True(correct >= 24, $"Only {correct}/30 sentences were parsed correctly (target: 24, i.e. 80%).");
    }

    [Fact]
    public async Task MissingCourt_AsksWhichCourt()
    {
        UseLanguage("he");
        var result = await new RuleBasedAiAssistant().ExtractBookingAsync(EvalSet.Context, "מחר ב-20:00 לשעתיים", CancellationToken.None);

        Assert.Null(result.Value.CourtId);
        Assert.Contains("באיזה מגרש", result.Value.ClarificationQuestion, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(MessageTone.Friendly, "היי")]
    [InlineData(MessageTone.Formal, "שלום")]
    public async Task Draft_UsesTheRequestedTone_AndKeepsTheIntent(MessageTone tone, string greeting)
    {
        UseLanguage("he");
        var result = await new RuleBasedAiAssistant().DraftMessageAsync(
            new Core.Abstractions.MessageDraftContext("הפועל נוער (דמו)", "האימון ביום חמישי עובר ל-21:00", tone), CancellationToken.None);

        Assert.StartsWith(greeting, result.Value.Body, StringComparison.Ordinal);
        Assert.Contains("האימון ביום חמישי עובר ל-21:00", result.Value.Body, StringComparison.Ordinal);
        Assert.DoesNotContain("(דמו)", result.Value.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InEnglish_QuestionAndDraftAreEnglish()
    {
        UseLanguage("en");
        var assistant = new RuleBasedAiAssistant();

        var booking = await assistant.ExtractBookingAsync(EvalSet.Context, "מחר ב-20:00 לשעתיים", CancellationToken.None);
        var draft = await assistant.DraftMessageAsync(
            new Core.Abstractions.MessageDraftContext("הפועל נוער (דמו)", "Practice moves to 21:00", MessageTone.Formal), CancellationToken.None);

        Assert.StartsWith("Which court?", booking.Value.ClarificationQuestion, StringComparison.Ordinal);
        Assert.Equal("Update from the coaching staff", draft.Value.Subject);
        Assert.StartsWith("Dear הפועל נוער players", draft.Value.Body, StringComparison.Ordinal);
    }
}
