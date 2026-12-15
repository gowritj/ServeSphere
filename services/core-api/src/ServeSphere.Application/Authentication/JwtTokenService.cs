using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ServeSphere.Domain.Entities;

namespace ServeSphere.Application.Authentication;

public sealed class JwtTokenService : IAuthTokenService
{
    private static readonly TimeSpan AccessTokenLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(30);
    private readonly byte[] _signingKey;

    public JwtTokenService(string signingKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signingKey);
        _signingKey = Encoding.UTF8.GetBytes(signingKey);
        if (_signingKey.Length < 32)
        {
            throw new ArgumentException("Jwt:Key must contain at least 32 UTF-8 bytes.", nameof(signingKey));
        }
    }

    public IssuedAccessToken CreateAccessToken(User user, IReadOnlyCollection<string> roles)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(roles);

        var now = DateTimeOffset.UtcNow;
        var expiresAt = now.Add(AccessTokenLifetime);
        var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "HS256", typ = "JWT" }));
        var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString("D"),
            ["tenant_id"] = user.TenantId.ToString("D"),
            ["role"] = roles.Distinct(StringComparer.Ordinal).ToArray(),
            ["iat"] = now.ToUnixTimeSeconds(),
            ["exp"] = expiresAt.ToUnixTimeSeconds()
        }));
        var unsignedToken = $"{header}.{payload}";
        var signature = HMACSHA256.HashData(_signingKey, Encoding.ASCII.GetBytes(unsignedToken));

        return new IssuedAccessToken($"{unsignedToken}.{Base64UrlEncode(signature)}", expiresAt);
    }

    public IssuedRefreshToken CreateRefreshToken(Guid tenantId)
    {
        var id = Guid.NewGuid();
        var secret = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var value = $"{tenantId:N}.{id:N}.{secret}";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

        return new IssuedRefreshToken(id, tenantId, value, hash, DateTimeOffset.UtcNow.Add(RefreshTokenLifetime));
    }

    public RefreshTokenIdentity? ParseRefreshToken(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3
            || !Guid.TryParseExact(parts[0], "N", out var tenantId)
            || !Guid.TryParseExact(parts[1], "N", out var id))
        {
            return null;
        }

        try
        {
            if (Base64UrlDecode(parts[2]).Length != 32)
            {
                return null;
            }
        }
        catch (FormatException)
        {
            return null;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        return new RefreshTokenIdentity(tenantId, id, hash);
    }

    private static string Base64UrlEncode(byte[] value) =>
        Convert.ToBase64String(value).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = (base64.Length % 4) switch
        {
            0 => base64,
            2 => base64 + "==",
            3 => base64 + "=",
            _ => throw new FormatException("Invalid base64url value.")
        };
        return Convert.FromBase64String(base64);
    }
}
