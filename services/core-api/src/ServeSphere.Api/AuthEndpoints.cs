using ServeSphere.Application.Authentication;
namespace ServeSphere.Api;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/guest", async (
            GuestRequest request,
            IAuthenticationService authenticationService,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.TenantSlug))
            {
                return Results.BadRequest(new { message = "Tenant slug is required." });
            }

            var token = await authenticationService.CreateGuestAsync(request.TenantSlug, cancellationToken);
            return token is null
                ? Results.NotFound()
                : Results.Ok(new { accessToken = token.Value, accessTokenExpiresAt = token.ExpiresAt });
        })
        .AllowAnonymous()
        .RequireRateLimiting("guest");

        endpoints.MapPost("/auth/login", async (
            LoginRequest request,
            IAuthenticationService authenticationService,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.TenantSlug)
                || string.IsNullOrWhiteSpace(request.Email)
                || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest(new { message = "Tenant slug, email, and password are required." });
            }

            var session = await authenticationService.LoginAsync(
                new LoginCommand(request.TenantSlug, request.Email, request.Password),
                cancellationToken);

            return session is null
                ? Results.Json(new { message = "Invalid tenant, email, or password." }, statusCode: StatusCodes.Status401Unauthorized)
                : Results.Ok(session);
        })
        .Produces<AuthTokenResponse>()
        .AllowAnonymous();

        endpoints.MapPost("/auth/refresh", async (
            RefreshRequest request,
            IAuthenticationService authenticationService,
            CancellationToken cancellationToken) =>
        {
            var session = string.IsNullOrWhiteSpace(request.RefreshToken)
                ? null
                : await authenticationService.RefreshAsync(request.RefreshToken, cancellationToken);

            return session is null
                ? Results.Json(new { message = "Invalid or expired refresh token." }, statusCode: StatusCodes.Status401Unauthorized)
                : Results.Ok(session);
        })
        .AllowAnonymous();

        endpoints.MapPost("/auth/logout", async (
            RefreshRequest request,
            IAuthenticationService authenticationService,
            CancellationToken cancellationToken) =>
        {
            if (!string.IsNullOrWhiteSpace(request.RefreshToken))
            {
                await authenticationService.RevokeRefreshTokenAsync(request.RefreshToken, cancellationToken);
            }

            return Results.NoContent();
        })
        .AllowAnonymous();

        return endpoints;
    }

    public static IEndpointRouteBuilder MapDevelopmentSeedEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/auth/dev-seed", async (
            DevelopmentSeedRequest request,
            IAuthenticationService authenticationService,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.TenantName)
                || string.IsNullOrWhiteSpace(request.TenantSlug)
                || string.IsNullOrWhiteSpace(request.Email)
                || string.IsNullOrWhiteSpace(request.DisplayName)
                || string.IsNullOrEmpty(request.Password))
            {
                return Results.BadRequest(new { message = "Tenant, user, and password details are required." });
            }

            var created = await authenticationService.SeedTenantOwnerAsync(
                request.TenantName,
                request.TenantSlug,
                request.Email,
                request.DisplayName,
                request.Password,
                cancellationToken);

            return created
                ? Results.Created("/auth/login", new { message = "Development tenant and Owner user created." })
                : Results.Conflict(new { message = "A tenant with that slug already exists." });
        })
        .AllowAnonymous();

        return endpoints;
    }

    public sealed record GuestRequest(string TenantSlug);

    public sealed record LoginRequest(string TenantSlug, string Email, string Password);

    public sealed record RefreshRequest(string RefreshToken);

    public sealed record DevelopmentSeedRequest(
        string TenantName,
        string TenantSlug,
        string Email,
        string DisplayName,
        string Password);
}
