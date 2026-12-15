using Courtside.Services.Security;

namespace Courtside.Services.Tests;

public sealed class Argon2PasswordHasherTests
{
    private readonly Argon2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_ThenVerify_Succeeds()
    {
        var hash = _hasher.Hash("Correct-Horse-Battery");

        Assert.StartsWith("argon2id$", hash, StringComparison.Ordinal);
        Assert.True(_hasher.Verify("Correct-Horse-Battery", hash));
    }

    [Fact]
    public void Verify_WrongPassword_Fails()
    {
        var hash = _hasher.Hash("Correct-Horse-Battery");

        Assert.False(_hasher.Verify("correct-horse-battery", hash));
    }

    [Fact]
    public void Hash_UsesRandomSalt()
    {
        Assert.NotEqual(_hasher.Hash("same-password-1"), _hasher.Hash("same-password-1"));
    }

    [Fact]
    public void Verify_MalformedHash_ReturnsFalse()
    {
        Assert.False(_hasher.Verify("anything", "not-a-hash"));
    }
}
