using System.Security.Cryptography;
using System.Text;

using Courtside.Core.Abstractions.Security;

namespace Courtside.Services.Security;

internal sealed class RefreshTokenFactory : IRefreshTokenFactory
{
    public (string RawToken, string TokenHash) Create()
    {
        // 256 bits of entropy, URL-safe so it fits in a cookie without encoding issues.
        var raw = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (raw, Hash(raw));
    }

    public string Hash(string rawToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
