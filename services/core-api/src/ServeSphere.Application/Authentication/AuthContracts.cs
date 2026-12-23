using ServeSphere.Domain.Entities;

namespace ServeSphere.Application.Authentication;

public sealed record LoginCommand(string TenantSlug, string Email, string Password);

public sealed record AuthTokenResponse(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken);

public sealed record IssuedAccessToken(string Value, DateTimeOffset ExpiresAt);

public sealed record RefreshTokenIdentity(Guid TenantId, Guid Id, string Hash);

public sealed record IssuedRefreshToken(
    Guid Id,
    Guid TenantId,
    string Value,
    string Hash,
    DateTimeOffset ExpiresAt);

public interface IPasswordService
{
    string Hash(User user, string password);

    bool Verify(User user, string password);
}

public interface IAuthTokenService
{
    IssuedAccessToken CreateAccessToken(User user, IReadOnlyCollection<string> roles);

    IssuedRefreshToken CreateRefreshToken(Guid tenantId);

    RefreshTokenIdentity? ParseRefreshToken(string token);
}

public interface IAuthenticationService
{
    Task<IssuedAccessToken?> CreateGuestAsync(string tenantSlug, CancellationToken cancellationToken);

    Task<AuthTokenResponse?> LoginAsync(LoginCommand command, CancellationToken cancellationToken);

    Task<AuthTokenResponse?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken);

    Task<bool> SeedTenantOwnerAsync(
        string tenantName,
        string tenantSlug,
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken);
}
