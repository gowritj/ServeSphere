using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace ServeSphere.Application;

public sealed class HttpContextTenantProvider(IHttpContextAccessor httpContextAccessor)
    : ITenantProvider, ITenantSelection
{
    private Guid? _selectedTenantId;

    public Guid? TenantId
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated == true)
            {
                var tenantClaim = user.FindFirst("tenant_id");
                if (tenantClaim is null)
                {
                    return null;
                }

                if (!Guid.TryParse(tenantClaim.Value, out var tenantId))
                {
                    throw new InvalidOperationException("The authenticated user's tenant_id claim must be a UUID.");
                }

                return tenantId;
            }

            return _selectedTenantId;
        }
    }

    public void SetTenantId(Guid tenantId) => _selectedTenantId = tenantId;
}
