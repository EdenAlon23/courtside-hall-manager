namespace Courtside.Services.Ai;

/// <summary>Bound from the "Ai" configuration section. The key comes only from the environment (Render: Ai__AnthropicApiKey).</summary>
public sealed class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>When empty, the rule-based assistant answers instead of Claude (demo and tests keep working without a key).</summary>
    public string? AnthropicApiKey { get; set; }

    /// <summary>Spec 03 §4.4: a small, cheap model is enough to turn one sentence into a structured booking.</summary>
    public string Model { get; set; } = "claude-haiku-5-5";

    public int DailyLimitPerUser { get; set; } = 30;

    public int TimeoutSeconds { get; set; } = 15;
}
