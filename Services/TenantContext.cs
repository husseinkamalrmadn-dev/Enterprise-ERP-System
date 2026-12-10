using System.Security.Claims;

namespace EnterpriseERP.API.Services;

public interface ITenantContext
{
    int? TenantId { get; }
    void SetTenantId(int tenantId);
}

public sealed class TenantContext : ITenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private int? _explicitTenantId;

    public TenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? TenantId
    {
        get
        {
            if (_explicitTenantId.HasValue)
                return _explicitTenantId;

            var claim = _httpContextAccessor.HttpContext?.User.FindFirstValue("tenant_id");
            return int.TryParse(claim, out var tenantId) && tenantId > 0 ? tenantId : null;
        }
    }

    public void SetTenantId(int tenantId)
    {
        if (tenantId <= 0)
            throw new ArgumentOutOfRangeException(nameof(tenantId), "Tenant ID must be positive.");

        _explicitTenantId = tenantId;
    }
}
