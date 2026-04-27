using ERPSB.Models;
using Microsoft.EntityFrameworkCore;

namespace ERPSB.Data;

public class CatalogDbContext : DbContext
{
    public DbSet<Tenant> Tenants { get; set; }

    public CatalogDbContext(DbContextOptions<CatalogDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        
        // Ensure Subdomain is unique
        modelBuilder.Entity<Tenant>()
            .HasIndex(t => t.Subdomain)
            .IsUnique();
    }
}
