using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ServeSphere.Application.Authentication;
using ServeSphere.Domain.Entities;

namespace ServeSphere.Tests;

public sealed class AuthenticationTokenTests
{
    private const string SigningKey = "unit-test-signing-key-with-at-least-32-bytes";

    [Fact]
    public void PasswordServiceHashesAndVerifiesPasswords()
    {
        var service = new PasswordService();
        var user = new User { Id = Guid.NewGuid(), TenantId = Guid.NewGuid() };

        user.PasswordHash = service.Hash(user, "correct horse battery staple");

        Assert.NotEqual("correct horse battery staple", user.PasswordHash);
        Assert.True(service.Verify(user, "correct horse battery staple"));
        Assert.False(service.Verify(user, "incorrect password"));
    }

    [Fact]
    public void JwtTokenContainsExpectedClaimsAndIsSigned()
    {
        var service = new JwtTokenService(SigningKey);
        var user = new User { Id = Guid.NewGuid(), TenantId = Guid.NewGuid() };

        var issued = service.CreateAccessToken(user, ["Owner", "Manager"]);

        var segments = issued.Value.Split('.');
        Assert.Equal(3, segments.Length);
        var payload = JsonDocument.Parse(DecodeBase64Url(segments[1])).RootElement;
        Assert.Equal(user.Id.ToString("D"), payload.GetProperty("sub").GetString());
        Assert.Equal(user.TenantId.ToString("D"), payload.GetProperty("tenant_id").GetString());
        Assert.Equal(new[] { "Owner", "Manager" }, payload.GetProperty("role").EnumerateArray()
            .Select(role => role.GetString()).ToArray());
        Assert.InRange(issued.ExpiresAt - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));

        var key = Encoding.UTF8.GetBytes(SigningKey);
        var expectedSignature = HMACSHA256.HashData(key, Encoding.ASCII.GetBytes($"{segments[0]}.{segments[1]}"));
        Assert.Equal(expectedSignature, DecodeBase64Url(segments[2]));
    }

    [Fact]
    public void RefreshTokenIsOpaqueAndParsingReturnsItsStoredHash()
    {
        var service = new JwtTokenService(SigningKey);
        var tenantId = Guid.NewGuid();

        var issued = service.CreateRefreshToken(tenantId);
        var parsed = service.ParseRefreshToken(issued.Value);

        Assert.NotNull(parsed);
        Assert.Equal(tenantId, parsed.TenantId);
        Assert.Equal(issued.Id, parsed.Id);
        Assert.Equal(issued.Hash, parsed.Hash);
        Assert.DoesNotContain(issued.Value, issued.Hash, StringComparison.Ordinal);
        Assert.Null(service.ParseRefreshToken("not-a-refresh-token"));
        Assert.True(issued.ExpiresAt > DateTimeOffset.UtcNow.AddDays(29));
    }

    private static byte[] DecodeBase64Url(string value)
    {
        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 += (base64.Length % 4) switch
        {
            0 => string.Empty,
            2 => "==",
            3 => "=",
            _ => throw new FormatException("Invalid base64url value.")
        };
        return Convert.FromBase64String(base64);
    }
}
