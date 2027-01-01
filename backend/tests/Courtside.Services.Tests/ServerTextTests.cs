using System.Globalization;
using System.Text.RegularExpressions;

using Courtside.Core.Entities;
using Courtside.Services.Bookings;
using Courtside.Services.Validation;

namespace Courtside.Services.Tests;

public sealed partial class ServerTextTests
{
    [Fact]
    public void Localize_FollowsUiCulture()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("he");
            Assert.Equal("הסיסמה נפוצה מדי.", ServerText.Localize("Password is too common."));
            CultureInfo.CurrentUICulture = new CultureInfo("en");
            Assert.Equal("Password is too common.", ServerText.Localize("Password is too common."));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>The AI box shows these messages as they are, so a Hebrew screen must never get an English one.</summary>
    [Theory]
    [InlineData("2027-01-11T06:30", 60)] // before opening
    [InlineData("2027-01-11T22:30", 60)] // after closing
    [InlineData("2027-01-11T20:00", 30)] // too short
    [InlineData("2027-01-11T08:00", 900)] // too long
    [InlineData("2027-01-11T20:00", 75)] // off the grid
    [InlineData("2027-01-10T09:00", 60)] // in the past
    [InlineData("2029-01-11T20:00", 60)] // too far ahead
    public void BookingRuleMessages_AreHebrewInHebrew(string start, int minutes)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("he");
            var errors = BookingRules.ValidateWindow(
                DateTime.Parse(start, CultureInfo.InvariantCulture),
                minutes,
                new HallSettings { Name = "Test" },
                new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero),
                TimeZoneInfo.FindSystemTimeZoneById("Asia/Jerusalem"));

            var messages = errors.Values.SelectMany(m => m).ToList();
            Assert.NotEmpty(messages);
            Assert.All(messages, m => Assert.DoesNotMatch("[A-Za-z{}]", m));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    /// <summary>Every custom validation message in the Services source has a Hebrew translation.</summary>
    [Fact]
    public void EveryLocalizedMessageInTheSource_HasHebrew()
    {
        var servicesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Courtside.Services"));
        var messages = Directory.EnumerateFiles(servicesDir, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => LocalizeCall().Matches(File.ReadAllText(f)).Select(m => Regex.Unescape(m.Groups[1].Value)))
            .Distinct()
            .ToList();

        Assert.NotEmpty(messages);
        Assert.DoesNotContain(messages, m => !ServerText.Hebrew.ContainsKey(m));
    }

    private static readonly string[] SourceProjects = ["Courtside.Core", "Courtside.Data", "Courtside.Services"];

    /// <summary>The client shows a conflict's text as it is, so every one needs Hebrew, wherever it is thrown.</summary>
    [Fact]
    public void EveryConflictMessageInTheSource_HasHebrew()
    {
        var src = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src"));
        var messages = SourceProjects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(src, project), "*.cs", SearchOption.AllDirectories))
            .SelectMany(f => ConflictMessage().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.NotEmpty(messages);
        Assert.DoesNotContain(messages, m => !ServerText.Hebrew.ContainsKey(m));
    }

    private static readonly string[] RequestProjects = ["Courtside.Services", "Courtside.Api"];

    /// <summary>The exception handler translates the fixed texts of a 400, so each one needs Hebrew too.</summary>
    [Fact]
    public void EveryFixedValidationMessageInTheSource_HasHebrew()
    {
        var src = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src"));
        var messages = RequestProjects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(src, project), "*.cs", SearchOption.AllDirectories))
            .SelectMany(f => FixedValidationMessage().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.NotEmpty(messages);
        Assert.DoesNotContain(messages, m => !ServerText.Hebrew.ContainsKey(m));
    }

    /// <summary>The scans above only see literals, and most newer messages are constants.</summary>
    [Fact]
    public void EveryMessageConstant_HasHebrew()
    {
        var constants = typeof(ServerText).GetFields().Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToList();

        Assert.NotEmpty(constants);
        Assert.DoesNotContain(constants, m => !ServerText.Hebrew.ContainsKey(m));
    }

    [GeneratedRegex("""new ConflictException\("([^"]+)"\)""")]
    private static partial Regex ConflictMessage();

    [GeneratedRegex("""(?:\["\w+"\] = \[|throw Invalid\()"([^"]+)"[\])]""")]
    private static partial Regex FixedValidationMessage();

    [GeneratedRegex("""ServerText\.Localize\("((?:[^"\\]|\\.)+)"[,)]""")]
    private static partial Regex LocalizeCall();
}
