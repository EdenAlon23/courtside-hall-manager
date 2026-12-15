using Courtside.Core.Enums;

namespace Courtside.Core.Entities;

/// <summary>One AI request: enforces the daily per-user quota and records token usage. Never stores the prompt text.</summary>
public sealed class AiUsageLog
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public AiFeature Feature { get; set; }
    public string Provider { get; set; } = string.Empty;
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public bool Success { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
