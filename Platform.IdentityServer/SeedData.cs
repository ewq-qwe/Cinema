using System.Security.Claims;
using Duende.IdentityModel;
using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer;

/// <summary>
/// Міграції трьох контекстів (PersistedGrantDbContext, ConfigurationDbContext, ApplicationDbContext) і сідінг:
/// clients / scopes / resources з <see cref="Config"/> у ConfigurationDbContext, тестові користувачі з ролями.
/// Ідемпотентно: наявні записи не дублюються.
/// </summary>
public static class SeedData
{
    public static async Task InitializeAsync(WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILogger<Program>>();

        await sp.GetRequiredService<PersistedGrantDbContext>().Database.MigrateAsync();
        await sp.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
        var config = sp.GetRequiredService<ConfigurationDbContext>();
        await config.Database.MigrateAsync();

        foreach (var client in Config.Clients(app.Configuration))
            if (!await config.Clients.AnyAsync(c => c.ClientId == client.ClientId))
                config.Clients.Add(client.ToEntity());
        foreach (var resource in Config.IdentityResources)
            if (!await config.IdentityResources.AnyAsync(r => r.Name == resource.Name))
                config.IdentityResources.Add(resource.ToEntity());
        foreach (var scope2 in Config.ApiScopes)
            if (!await config.ApiScopes.AnyAsync(s => s.Name == scope2.Name))
                config.ApiScopes.Add(scope2.ToEntity());
        foreach (var api in Config.ApiResources)
            if (!await config.ApiResources.AnyAsync(r => r.Name == api.Name))
                config.ApiResources.Add(api.ToEntity());
        var added = await config.SaveChangesAsync();
        if (added > 0) logger.LogInformation("IdentityServer configuration seeded: {Rows} rows", added);

        // ---------- Ролі й тестові користувачі (паролі — лише для розробки, з конфігурації) ----------
        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Admin", "User" })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        var password = app.Configuration["Seed:UserPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        await EnsureUserAsync(users, "alice", "alice@cinema.local", "Аліса Коваль", password, ["Admin", "User"], logger);
        await EnsureUserAsync(users, "bob", "bob@cinema.local", "Богдан Мельник", password, ["User"], logger);
    }

    private static async Task EnsureUserAsync(UserManager<ApplicationUser> users, string name, string email, string fullName,
        string password, string[] roles, ILogger logger)
    {
        if (await users.FindByNameAsync(name) is not null) return;
        var user = new ApplicationUser { UserName = name, Email = email, EmailConfirmed = true, FullName = fullName };
        var result = await users.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            logger.LogWarning("Seed user {User} not created: {Errors}", name, string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }
        await users.AddClaimsAsync(user, [new Claim(JwtClaimTypes.Name, fullName), new Claim(JwtClaimTypes.Email, email)]);
        await users.AddToRolesAsync(user, roles);
        logger.LogInformation("Seed user {User} created with roles {Roles}", name, roles);
    }
}
