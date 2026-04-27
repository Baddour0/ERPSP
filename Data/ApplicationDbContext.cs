using ERPSB.Models;
using ERPSB.Services;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Data;

public class ApplicationDbContext : DbContext
{
    private readonly ITenantService _tenantService;

    // ERP specific tables
    public DbSet<Account> Accounts { get; set; }
    public DbSet<JournalEntry> JournalEntries { get; set; }
    public DbSet<JournalLine> JournalLines { get; set; }
    public DbSet<Invoice> Invoices { get; set; }
    public DbSet<InvoiceLine> InvoiceLines { get; set; }
    public DbSet<Partner> Partners { get; set; }

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, ITenantService tenantService)
        : base(options)
    {
        _tenantService = tenantService;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        var tenant = _tenantService.CurrentTenant;

        // Switch the database connection on the fly based on the tenant!
        if (tenant != null && !string.IsNullOrEmpty(tenant.ConnectionString))
        {
            optionsBuilder.UseNpgsql(tenant.ConnectionString);
        }
        
        base.OnConfiguring(optionsBuilder);
    }
}
