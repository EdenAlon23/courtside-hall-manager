using System.Globalization;
using System.Text.RegularExpressions;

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

    /// <summary>Every custom validation message in the Services source has a Hebrew translation.</summary>
    [Fact]
    public void EveryLocalizedMessageInTheSource_HasHebrew()
    {
        var servicesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/Courtside.Services"));
        var messages = Directory.EnumerateFiles(servicesDir, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => LocalizeCall().Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value))
            .Distinct()
            .ToList();

        Assert.NotEmpty(messages);
        Assert.DoesNotContain(messages, m => !ServerText.Hebrew.ContainsKey(m));
    }

    [GeneratedRegex("""ServerText\.Localize\("([^"]+)"\)""")]
    private static partial Regex LocalizeCall();
}
