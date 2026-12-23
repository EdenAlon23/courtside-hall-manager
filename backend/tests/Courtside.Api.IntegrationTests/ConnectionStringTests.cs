using Courtside.Data;

using Npgsql;

namespace Courtside.Api.IntegrationTests;

public sealed class ConnectionStringTests
{
    private const string Plain = "Host=db.test; Database=neondb; Username=app; Password=secret; SSL Mode=VerifyFull; Channel Binding=Require;";

    [Theory]
    [InlineData(Plain)]
    [InlineData("\"" + Plain + "\"")]
    [InlineData("  \"" + Plain + "\"\n")]
    public void Unquote_CopiedFromNeon_IsAcceptedByNpgsql(string pasted)
    {
        var parsed = new NpgsqlConnectionStringBuilder(DependencyInjection.Unquote(pasted));

        Assert.Equal("db.test", parsed.Host);
        Assert.Equal("secret", parsed.Password);
    }

    [Theory]
    [InlineData("Host=db.test;Password=\"a;b\"")] // a quoted value at the end is not a wrapped string
    [InlineData("\"")]
    [InlineData("")]
    [InlineData(null)]
    public void Unquote_NotWrapped_IsLeftAlone(string? value)
    {
        Assert.Equal(value, DependencyInjection.Unquote(value));
    }
}
