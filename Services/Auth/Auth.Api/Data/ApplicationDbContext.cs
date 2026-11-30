using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Data;

/// <summary>Користувач Auth Service: стандартні поля Identity + профіль.</summary>
public class ApplicationUser : IdentityUser
{
    public string? FullName { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<RefreshToken> RefreshTokens { get; set; } = [];
}

/// <summary>
/// Refresh token у БД. Зберігається НЕ сам токен, а SHA-256 від нього: витік таблиці не дає робочих токенів.
/// Rotation: при /auth/refresh-token старий отримує RevokedAt + ReplacedByTokenHash, створюється новий.
/// </summary>
public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public string TokenHash { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? CreatedByIp { get; set; }

    public DateTime? RevokedAt { get; set; }
    public string? RevokedByIp { get; set; }
    public string? ReasonRevoked { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsRevoked => RevokedAt is not null;
    public bool IsActive => !IsRevoked && !IsExpired;
}

/// <summary>
/// Окрема база IdentityDb (ресурс AppHost): стандартні таблиці Identity (AspNetUsers, AspNetRoles, AspNetUserRoles,
/// AspNetUserTokens …) + власна таблиця RefreshTokens.
/// </summary>
public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(u => u.Property(x => x.FullName).HasMaxLength(150));

        builder.Entity<RefreshToken>(t =>
        {
            t.ToTable("RefreshTokens");
            t.HasKey(x => x.Id);
            t.Property(x => x.TokenHash).IsRequired().HasMaxLength(64).IsUnicode(false);
            t.HasIndex(x => x.TokenHash).IsUnique();
            t.Property(x => x.ReplacedByTokenHash).HasMaxLength(64).IsUnicode(false);
            t.Property(x => x.CreatedByIp).HasMaxLength(45);
            t.Property(x => x.RevokedByIp).HasMaxLength(45);
            t.Property(x => x.ReasonRevoked).HasMaxLength(100);
            t.HasOne(x => x.User).WithMany(u => u.RefreshTokens).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            t.HasIndex(x => new { x.UserId, x.RevokedAt });
            t.Ignore(x => x.IsExpired);
            t.Ignore(x => x.IsRevoked);
            t.Ignore(x => x.IsActive);
        });
    }
}

/// <summary>Ролі Auth Service — створюються під час старту (<see cref="IdentitySeeder"/>).</summary>
public static class Roles
{
    public const string User = "User";
    public const string Admin = "Admin";
    public static readonly string[] All = [User, Admin];
}

/// <summary>Ролі User / Admin і (у Development) адміністратор із конфігурації Seed:AdminEmail / Seed:AdminPassword.</summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, ILogger logger)
    {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
            {
                await roles.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Role {Role} created", role);
            }

        var email = config["Seed:AdminEmail"];
        var password = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByEmailAsync(email) is not null) return;
        var admin = new ApplicationUser { UserName = "admin", Email = email, EmailConfirmed = true, FullName = "Адміністратор кінотеатру" };
        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
        {
            logger.LogWarning("Seed admin not created: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }
        await users.AddToRolesAsync(admin, Roles.All);
        logger.LogInformation("Seed admin {Email} created with roles {Roles}", email, Roles.All);
    }
}
