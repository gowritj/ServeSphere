using Microsoft.EntityFrameworkCore;
using ServeSphere.Application;
using ServeSphere.Application.Authentication;
using ServeSphere.Domain.Entities;
using ServeSphere.Infrastructure.Persistence;

namespace ServeSphere.Infrastructure.Authentication;

public sealed class AuthenticationService(
    AppDbContext dbContext,
    ITenantSelection tenantSelection,
    IPasswordService passwordService,
    IAuthTokenService tokenService) : IAuthenticationService
{
    public async Task<IssuedAccessToken?> CreateGuestAsync(string tenantSlug, CancellationToken cancellationToken)
    {
        if (await ResolveTenantAsync(tenantSlug, cancellationToken) is not Guid tenantId)
        {
            return null;
        }

        // Orders reference a real tenant user. Guests have no password or refresh token.
        tenantSelection.SetTenantId(tenantId);
        var id = Guid.NewGuid();
        var guest = new User
        {
            Id = id,
            TenantId = tenantId,
            Email = $"guest-{id:N}@guest.invalid",
            DisplayName = "Guest"
        };
        dbContext.Users.Add(guest);
        await dbContext.SaveChangesAsync(cancellationToken);
        return tokenService.CreateAccessToken(guest, ["Customer"]);
    }

    public async Task<AuthTokenResponse?> LoginAsync(
        LoginCommand command,
        CancellationToken cancellationToken)
    {
        var tenantId = await ResolveTenantAsync(command.TenantSlug, cancellationToken);
        if (tenantId is null)
        {
            _ = passwordService.Hash(new User(), command.Password);
            return null;
        }

        tenantSelection.SetTenantId(tenantId.Value);
        var email = command.Email.Trim().ToLowerInvariant();
        var user = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.TenantId == tenantId.Value
                && candidate.Email.ToLower() == email,
            cancellationToken);

        if (user is null || user.PasswordHash is null)
        {
            _ = passwordService.Hash(new User(), command.Password);
            return null;
        }

        if (!passwordService.Verify(user, command.Password))
        {
            return null;
        }

        if (!user.IsActive)
        {
            return null;
        }

        var roles = await GetRolesAsync(user, cancellationToken);
        return await CreateSessionAsync(user, roles, cancellationToken);
    }

    public async Task<AuthTokenResponse?> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var identity = tokenService.ParseRefreshToken(refreshToken);
        if (identity is null)
        {
            return null;
        }

        tenantSelection.SetTenantId(identity.TenantId);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var consumed = await dbContext.RefreshTokens
            .Where(token => token.TenantId == identity.TenantId
                && token.Id == identity.Id
                && token.TokenHash == identity.Hash
                && token.RevokedAt == null
                && token.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevokedAt, now),
                cancellationToken);

        if (consumed != 1)
        {
            return null;
        }

        var refreshTokenUserId = await GetRefreshTokenUserIdAsync(identity, cancellationToken);
        var user = await dbContext.Users.SingleOrDefaultAsync(
            candidate => candidate.TenantId == identity.TenantId
                && candidate.Id == refreshTokenUserId,
            cancellationToken);

        if (user is null || !user.IsActive)
        {
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        var roles = await GetRolesAsync(user, cancellationToken);
        var session = await CreateSessionAsync(user, roles, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return session;
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var identity = tokenService.ParseRefreshToken(refreshToken);
        if (identity is null)
        {
            return;
        }

        tenantSelection.SetTenantId(identity.TenantId);
        await dbContext.RefreshTokens
            .Where(token => token.TenantId == identity.TenantId
                && token.Id == identity.Id
                && token.TokenHash == identity.Hash
                && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevokedAt, DateTimeOffset.UtcNow),
                cancellationToken);
    }

    public async Task<bool> SeedTenantOwnerAsync(
        string tenantName,
        string tenantSlug,
        string email,
        string displayName,
        string password,
        CancellationToken cancellationToken)
    {
        var normalizedSlug = tenantSlug.Trim().ToLowerInvariant();
        if (await ResolveTenantAsync(normalizedSlug, cancellationToken) is not null)
        {
            return false;
        }

        var tenantId = Guid.NewGuid();
        tenantSelection.SetTenantId(tenantId);
        var tenant = new Tenant
        {
            TenantId = tenantId,
            Name = tenantName.Trim(),
            Slug = normalizedSlug
        };
        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Email = email.Trim().ToLowerInvariant(),
            DisplayName = displayName.Trim(),
            IsActive = true
        };
        user.PasswordHash = passwordService.Hash(user, password);
        var ownerRole = new Role { Id = Guid.NewGuid(), TenantId = tenantId, Name = "Owner" };
        var userRole = new UserRole
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            UserId = user.Id,
            RoleId = ownerRole.Id
        };

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        dbContext.AddRange(tenant, user, ownerRole, userRole);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<AuthTokenResponse> CreateSessionAsync(
        User user,
        IReadOnlyCollection<string> roles,
        CancellationToken cancellationToken)
    {
        var accessToken = tokenService.CreateAccessToken(user, roles);
        var refreshToken = tokenService.CreateRefreshToken(user.TenantId);
        dbContext.RefreshTokens.Add(new RefreshToken
        {
            Id = refreshToken.Id,
            TenantId = refreshToken.TenantId,
            UserId = user.Id,
            TokenHash = refreshToken.Hash,
            ExpiresAt = refreshToken.ExpiresAt
        });
        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthTokenResponse(accessToken.Value, accessToken.ExpiresAt, refreshToken.Value);
    }

    private async Task<string[]> GetRolesAsync(User user, CancellationToken cancellationToken) =>
        await dbContext.UserRoles
            .Where(userRole => userRole.TenantId == user.TenantId && userRole.UserId == user.Id)
            .Join(
                dbContext.Roles,
                userRole => new { userRole.TenantId, Id = userRole.RoleId },
                role => new { role.TenantId, role.Id },
                (_, role) => role.Name)
            .Distinct()
            .ToArrayAsync(cancellationToken);

    private async Task<Guid?> ResolveTenantAsync(string tenantSlug, CancellationToken cancellationToken)
    {
        await dbContext.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = dbContext.Database.GetDbConnection();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT public.resolve_tenant(@tenant_slug);";
            var parameter = command.CreateParameter();
            parameter.ParameterName = "tenant_slug";
            parameter.Value = tenantSlug.Trim().ToLowerInvariant();
            command.Parameters.Add(parameter);

            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is Guid id ? id : null;
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }

    private async Task<Guid> GetRefreshTokenUserIdAsync(
        RefreshTokenIdentity identity,
        CancellationToken cancellationToken)
    {
        return await dbContext.RefreshTokens
            .Where(token => token.TenantId == identity.TenantId && token.Id == identity.Id)
            .Select(token => token.UserId)
            .SingleAsync(cancellationToken);
    }
}
