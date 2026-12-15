using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using ServeSphere.Application;

namespace ServeSphere.Tests;

public sealed class HttpContextTenantProviderTests
{
    [Fact]
    public void ReadsTenantIdFromAuthenticatedUsersClaim()
    {
        var tenantId = Guid.NewGuid();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity(
                    [new Claim("tenant_id", tenantId.ToString("D"))],
                    authenticationType: "test"))
        };
        var provider = new HttpContextTenantProvider(new HttpContextAccessor { HttpContext = httpContext });

        Assert.Equal(tenantId, provider.TenantId);
    }

    [Fact]
    public void IgnoresTenantClaimsWhenUserIsNotAuthenticated()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("tenant_id", Guid.NewGuid().ToString("D"))]))
        };
        var provider = new HttpContextTenantProvider(new HttpContextAccessor { HttpContext = httpContext });

        Assert.Null(provider.TenantId);
    }

    [Fact]
    public void RejectsMalformedTenantClaims()
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(
                new ClaimsIdentity([new Claim("tenant_id", "not-a-uuid")], authenticationType: "test"))
        };
        var provider = new HttpContextTenantProvider(new HttpContextAccessor { HttpContext = httpContext });

        Assert.Throws<InvalidOperationException>(() => _ = provider.TenantId);
    }

    [Fact]
    public void UsesResolvedTenantIdForUnauthenticatedRequests()
    {
        var tenantId = Guid.NewGuid();
        var provider = new HttpContextTenantProvider(new HttpContextAccessor());

        provider.SetTenantId(tenantId);

        Assert.Equal(tenantId, provider.TenantId);
    }
}
