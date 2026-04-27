using ERPSB.Models;

namespace ERPSB.Services;

public class TenantService : ITenantService
{
    public Tenant? CurrentTenant { get; private set; }

    public void SetTenant(Tenant tenant)
    {
        CurrentTenant = tenant;
    }
}
