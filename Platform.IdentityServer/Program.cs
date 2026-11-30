using System.Reflection;
using Duende.IdentityServer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;
using Platform.ServiceDefaults.Correlation;

var builder = WebApplication.CreateBuilder(args);

// ---------- Лаб. 05: Serilog, OpenTelemetry, health checks ----------
builder.AddServiceDefaults();

// ---------- Окремий SQL Server з базою IdentityServerDb (ресурс AppHost identityserver-sql) — ізоляція від бізнес-БД ----------
var connectionString = builder.Configuration.GetConnectionString("IdentityServerDb")
    ?? throw new InvalidOperationException("Connection string 'IdentityServerDb' is missing");
var migrationsAssembly = typeof(Program).GetTypeInfo().Assembly.GetName().Name;
builder.Services.AddHealthChecks().AddSqlServer(connectionString, name: "identityserver-db", tags: ["database", "ready"]);

builder.Services.AddRazorPages();   // Quickstart UI: логін, consent, вихід

// ---------- ASP.NET Identity (користувачі IdentityServer) ----------
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(migrationsAssembly)));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;   // та сама політика, що й в Auth Service: довжина + цифра + великі / малі літери
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// ---------- IdentityServer: ASP.NET Identity + EF-сховища конфігурації (clients, scopes) й операційних даних (grants, keys) ----------
builder.Services.AddIdentityServer(options =>
    {
        options.IssuerUri = builder.Configuration["IdentityServer:IssuerUri"] ?? Config.DefaultIssuer;   // стабільний iss для мікросервісів
        options.Events.RaiseErrorEvents = true;
        options.Events.RaiseInformationEvents = true;
        options.Events.RaiseFailureEvents = true;
        options.Events.RaiseSuccessEvents = true;
        options.EmitStaticAudienceClaim = false;
    })
    .AddAspNetIdentity<ApplicationUser>()
    .AddConfigurationStore(options =>
        options.ConfigureDbContext = b => b.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(migrationsAssembly)))
    .AddOperationalStore(options =>
    {
        options.ConfigureDbContext = b => b.UseSqlServer(connectionString, sql => sql.MigrationsAssembly(migrationsAssembly));
        options.EnableTokenCleanup = true;   // прострочені grants прибираються у фоні
    })
    .AddProfileService<RoleProfileService>()   // роль користувача → claim "role" у токені
    .AddLicenseSummary();

var app = builder.Build();

// ---------- Міграції трьох контекстів + сідінг clients / ресурсів / тестових користувачів ----------
await SeedData.InitializeAsync(app);

app.UseMiddleware<CorrelationIdMiddleware>();
if (app.Environment.IsDevelopment())
    app.UseDeveloperExceptionPage();

app.UseStaticFiles();
app.UseRouting();
app.UseIdentityServer();   // /connect/authorize, /connect/token, /.well-known/openid-configuration …
app.UseAuthorization();
app.MapRazorPages().RequireAuthorization();
app.MapDefaultEndpoints();

app.Run();

/// <summary>Додає ролі ASP.NET Identity в access token (claim "role") — для перевірки ролей у мікросервісах.</summary>
public sealed class RoleProfileService(
    UserManager<ApplicationUser> users,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory)
    : Duende.IdentityServer.AspNetIdentity.ProfileService<ApplicationUser>(users, claimsFactory)
{
    protected override async Task GetProfileDataAsync(Duende.IdentityServer.Models.ProfileDataRequestContext context, ApplicationUser user)
    {
        await base.GetProfileDataAsync(context, user);
        var roles = await UserManager.GetRolesAsync(user);
        context.IssuedClaims.AddRange(roles.Select(r => new System.Security.Claims.Claim("role", r)));
    }
}
