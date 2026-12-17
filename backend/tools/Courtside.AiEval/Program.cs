// Usage: Ai__AnthropicApiKey=... dotnet run --project tools/Courtside.AiEval [-- rules]
// Runs the 30 Hebrew sentences through the configured provider and prints the score (target: 24/30).
using System.Globalization;

using Courtside.Core.Abstractions;
using Courtside.Services.Ai;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

// The set is Hebrew, so clarification questions should be too (the API gets this from Accept-Language).
CultureInfo.CurrentUICulture = new CultureInfo("he");

var evalSet = BookingEvalSet.Load(Path.Combine(AppContext.BaseDirectory, "booking-eval-he.json"));
var key = Environment.GetEnvironmentVariable("Ai__AnthropicApiKey");
var useRules = args.Contains("rules") || string.IsNullOrWhiteSpace(key);

IAiAssistant assistant = useRules
    ? new RuleBasedAiAssistant()
    : new ClaudeAiAssistant(Options.Create(new AiOptions { AnthropicApiKey = key }), NullLogger<ClaudeAiAssistant>.Instance);

Console.WriteLine($"Provider: {assistant.ProviderName}");
int correct = 0, inputTokens = 0, outputTokens = 0;
foreach (var testCase in evalSet.Cases)
{
    var result = await assistant.ExtractBookingAsync(evalSet.Context, testCase.Text, CancellationToken.None);
    inputTokens += result.InputTokens;
    outputTokens += result.OutputTokens;
    var diffs = BookingEvalSet.Compare(testCase, result.Value);
    Console.WriteLine(diffs.Count == 0 ? $"✓ {testCase.Text}" : $"✗ {testCase.Text}\n    {string.Join("; ", diffs)}");
    if (diffs.Count == 0) correct++;
}

Console.WriteLine($"\n{correct}/{evalSet.Cases.Count} fully correct ({100.0 * correct / evalSet.Cases.Count:F0}%). Tokens: {inputTokens} in, {outputTokens} out.");
return correct >= evalSet.Cases.Count * 0.8 ? 0 : 1;
