using System.Text.Json;

using Courtside.Services.Ai;

namespace Courtside.Services.Tests.Ai;

/// <summary>
/// The Messages API rejected <c>{"type": ["string","null"], "enum": [...]}</c> with a 400 ("Enum value ... does not match
/// declared type"), which broke the live booking assistant. These tests pin the shape that the API accepts.
/// </summary>
public class ClaudeToolSchemaTests
{
    [Fact]
    public void NullableEnum_is_anyOf_string_enum_or_null()
    {
        var json = JsonSerializer.SerializeToElement(ClaudeAiAssistant.NullableEnum(["a", "b"]));

        Assert.False(json.TryGetProperty("type", out _));
        Assert.False(json.TryGetProperty("enum", out _));
        var options = json.GetProperty("anyOf").EnumerateArray().ToArray();
        Assert.Equal(2, options.Length);
        Assert.Equal("string", options[0].GetProperty("type").GetString());
        Assert.Equal(["a", "b"], options[0].GetProperty("enum").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("null", options[1].GetProperty("type").GetString());
    }

    [Fact]
    public void NullableEnum_without_ids_allows_only_null()
    {
        var json = JsonSerializer.SerializeToElement(ClaudeAiAssistant.NullableEnum([]));

        Assert.Equal("null", json.GetProperty("type").GetString());
        Assert.False(json.TryGetProperty("anyOf", out _));
    }
}
