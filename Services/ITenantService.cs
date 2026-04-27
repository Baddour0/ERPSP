using ERPSB.Models;

namespace ERPSB.Services;

public interface ITenantService
{
    Tenant? CurrentTenant { get; }
    void SetTenant(Tenant tenant);
}
