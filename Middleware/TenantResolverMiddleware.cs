using ERPSB.Data;
using ERPSB.Services;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Middleware;

public class TenantResolverMiddleware
{
    private readonly RequestDelegate _next;

    public TenantResolverMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, CatalogDbContext catalogDb, ITenantService tenantService)
    {
        // ── Strategy 1: X-Tenant-Id (Guid) — original header ──────────────────
        var tenantIdHeader = context.Request.Headers["X-Tenant-Id"].FirstOrDefault();
        if (!string.IsNullOrEmpty(tenantIdHeader) && Guid.TryParse(tenantIdHeader, out Guid tenantId))
        {
            var tenant = await catalogDb.Tenants
                .FirstOrDefaultAsync(t => t.Id == tenantId && t.IsActive);

            if (tenant is null)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync("Tenant not found or inactive.");
                return;
            }

            tenantService.SetTenant(tenant);
            await _next(context);
            return;
        }

        // ── Strategy 2: X-Tenant (subdomain string) — used by the frontend ────
        var subdomainHeader = context.Request.Headers["X-Tenant"].FirstOrDefault();
        if (!string.IsNullOrEmpty(subdomainHeader))
        {
            var tenant = await catalogDb.Tenants
                .FirstOrDefaultAsync(t => t.Subdomain == subdomainHeader && t.IsActive);

            if (tenant is null)
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsync($"Tenant '{subdomainHeader}' not found or inactive.");
                return;
            }

            tenantService.SetTenant(tenant);
            await _next(context);
            return;
        }

        // ── Strategy 3: Subdomain from Host header (e.g. acme.erpsb.com) ──────
        var host      = context.Request.Host.Host; // e.g. "acme.erpsb.com"
        var subdomain = host.Split('.').FirstOrDefault();
        if (!string.IsNullOrEmpty(subdomain)
            && subdomain != "localhost"
            && subdomain != "www")
        {
            var tenant = await catalogDb.Tenants
                .FirstOrDefaultAsync(t => t.Subdomain == subdomain && t.IsActive);

            if (tenant is not null)
            {
                tenantService.SetTenant(tenant);
                await _next(context);
                return;
            }
        }

        // ── No tenant resolved ────────────────────────────────────────────────
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        await context.Response.WriteAsync(
            "No tenant identifier provided. " +
            "Send 'X-Tenant-Id' (Guid), 'X-Tenant' (subdomain), or use a tenant subdomain in the Host.");
    }
}

// Extension for clean registration in Program.cs
public static class TenantResolverMiddlewareExtensions
{
    public static IApplicationBuilder UseTenantResolver(this IApplicationBuilder builder)
        => builder.UseMiddleware<TenantResolverMiddleware>();
}
