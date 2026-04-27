using ERPSB.Data;
using ERPSB.Middleware;
using ERPSB.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ── Controllers ────────────────────────────────────────────────────────────
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// ── CORS — allow the frontend (file:// and any localhost port) ─────────────
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy
            .WithOrigins(
                "null",                         // file:// opened locally
                "http://localhost",
                "http://localhost:3000",
                "http://localhost:5173",
                "http://127.0.0.1",
                "http://127.0.0.1:5500"         // VS Code Live Server
            )
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// ── Multi-Tenancy ──────────────────────────────────────────────────────────
builder.Services.AddScoped<ITenantService, TenantService>();

// Catalog (master) database — stores tenant registry
builder.Services.AddDbContext<CatalogDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("CatalogConnection")));

// Application (tenant) database — connection is resolved per-request from tenant config
builder.Services.AddDbContext<ApplicationDbContext>();

// ── Build ──────────────────────────────────────────────────────────────────
var app = builder.Build();

// ── Pipeline ───────────────────────────────────────────────────────────────
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("FrontendPolicy");          // MUST come before auth + controllers
app.UseHttpsRedirection();
app.UseTenantResolver();                // resolve X-Tenant → DB connection
app.UseAuthorization();
app.MapControllers();

// ── Health / Tenant Info ───────────────────────────────────────────────────
app.MapGet("/api/tenant-info", (ITenantService tenantService) =>
{
    var t = tenantService.CurrentTenant;
    return Results.Ok(new
    {
        Message        = $"Connected to tenant: {t?.Name}",
        Subdomain      = t?.Subdomain,
        DatabasePath   = t?.ConnectionString,
    });
});

app.Run();
