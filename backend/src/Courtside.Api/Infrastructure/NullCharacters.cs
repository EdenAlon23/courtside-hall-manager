using System.Text.Json;
using System.Text.Json.Serialization;

namespace Courtside.Api.Infrastructure;

/// <summary>
/// PostgreSQL text can't hold U+0000, so a NUL that reaches the database fails there as a 500. No real input contains
/// one, so it is refused at the edge: here for query strings, and in <see cref="NoNullCharacterStringConverter"/> for JSON.
/// </summary>
internal sealed class RejectNullCharactersMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        // The value is only decoded when an escaped NUL is present; an unescaped one never gets past Kestrel.
        if (context.Request.QueryString.Value?.Contains("%00", StringComparison.Ordinal) == true
            && context.Request.Query.Any(q => q.Key.Contains('\0', StringComparison.Ordinal)
                || q.Value.Any(v => v?.Contains('\0', StringComparison.Ordinal) == true)))
        {
            // UseStatusCodePages adds the Problem Details body.
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return Task.CompletedTask;
        }
        return next(context);
    }
}

/// <summary>Reads JSON strings and turns one with a NUL character into a normal 400 validation error.</summary>
internal sealed class NoNullCharacterStringConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return value?.Contains('\0', StringComparison.Ordinal) == true
            ? throw new JsonException("Text can't contain the NUL character.")
            : value;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}
