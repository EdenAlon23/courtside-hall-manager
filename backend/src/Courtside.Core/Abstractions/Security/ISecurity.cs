using Courtside.Core.Entities;

namespace Courtside.Core.Abstractions.Security;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string encodedHash);
}

public interface IAccessTokenIssuer
{
    (string Token, DateTimeOffset ExpiresAt) Issue(User user);
}

public interface IRefreshTokenFactory
{
    /// <summary>Creates a cryptographically random token and its SHA-256 hash.</summary>
    (string RawToken, string TokenHash) Create();

    string Hash(string rawToken);
}
