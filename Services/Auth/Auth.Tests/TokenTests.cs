using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Auth.Tests;

/// <summary>Лаб. 09: JWT-сервіс (access 15 хв, claims) і refresh-токени (7 днів, хеш у БД, ротація, виявлення повторного використання).</summary>
public class TokenTests
{
    private static readonly JwtSettings Settings = new() { SecretKey = new string('k', 48) };
    private static JwtTokenService Jwt() => new(Options.Create(Settings), TimeProvider.System);

    private static ApplicationDbContext Db() =>
        new(new DbContextOptionsBuilder<ApplicationDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static readonly ApplicationUser User = new() { Id = "u-1", UserName = "bob", Email = "bob@cinema.local" };

    [Fact]
    public async Task Access_token_lives_15_minutes_and_carries_sub_username_and_roles()
    {
        var jwt = Jwt();
        var (token, expires) = jwt.GenerateAccessToken(User, ["User", "Admin"]);
        var parsed = new JsonWebTokenHandler().ReadJsonWebToken(token);

        Assert.Equal("u-1", parsed.Subject);
        Assert.Equal("bob", parsed.GetClaim("unique_name").Value);
        Assert.Equal(["User", "Admin"], parsed.Claims.Where(c => c.Type == "role").Select(c => c.Value));
        Assert.Equal(TimeSpan.FromMinutes(15), parsed.ValidTo - parsed.IssuedAt);
        Assert.Equal("cinema-auth", parsed.Issuer);
        Assert.NotNull(await jwt.ValidateTokenAsync(token));
        Assert.Null(await jwt.ValidateTokenAsync(token[..^4] + "AAAA"));   // зіпсований підпис
        Assert.True(expires > DateTime.UtcNow.AddMinutes(14));
    }

    [Fact]
    public void Refresh_token_lives_7_days_and_only_its_hash_is_stored()
    {
        var (raw, entity) = Jwt().GenerateRefreshToken("u-1", "127.0.0.1");

        Assert.Equal(TimeSpan.FromDays(7), entity.ExpiresAt - entity.CreatedAt);
        Assert.NotEqual(raw, entity.TokenHash);
        Assert.Equal(64, entity.TokenHash.Length);   // SHA-256 hex
        Assert.True(raw.Length >= 80);                // 64 випадкові байти
    }

    [Fact]
    public async Task Rotation_revokes_old_token_and_issues_a_new_one()
    {
        await using var db = Db();
        db.Users.Add(User);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new RefreshTokenService(db, Jwt(), NullLogger<RefreshTokenService>.Instance);
        var first = await service.IssueAsync("u-1", "ip", TestContext.Current.CancellationToken);

        var (outcome, _, second) = await service.RotateAsync(first, "ip", TestContext.Current.CancellationToken);

        Assert.Equal(RefreshOutcome.Ok, outcome);
        Assert.NotEqual(first, second);
        var old = await db.RefreshTokens.SingleAsync(t => t.ReasonRevoked == "Replaced", TestContext.Current.CancellationToken);
        Assert.Equal(Jwt().Hash(second!), old.ReplacedByTokenHash);
    }

    [Fact]
    public async Task Reuse_of_revoked_token_revokes_all_sessions()
    {
        await using var db = Db();
        db.Users.Add(User);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        var service = new RefreshTokenService(db, Jwt(), NullLogger<RefreshTokenService>.Instance);
        var first = await service.IssueAsync("u-1", "ip", TestContext.Current.CancellationToken);
        var (_, _, second) = await service.RotateAsync(first, "ip", TestContext.Current.CancellationToken);

        var (reuse, _, _) = await service.RotateAsync(first, "attacker", TestContext.Current.CancellationToken);
        var (afterReuse, _, _) = await service.RotateAsync(second!, "ip", TestContext.Current.CancellationToken);

        Assert.Equal(RefreshOutcome.ReuseDetected, reuse);
        Assert.Equal(RefreshOutcome.ReuseDetected, afterReuse);   // законний новий токен теж відкликано
        Assert.DoesNotContain(await db.RefreshTokens.ToListAsync(TestContext.Current.CancellationToken), t => t.IsActive);
    }
}
