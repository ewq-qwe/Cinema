using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Auth.Api.Data;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Api.Services;

/// <summary>Налаштування JWT (секція Authentication:AuthService). Секрет передає AppHost параметром jwt-secret.</summary>
public sealed class JwtSettings
{
    public const string SectionName = "Authentication:AuthService";

    public string Issuer { get; set; } = "cinema-auth";
    public string Audience { get; set; } = "cinema-platform";
    public string SecretKey { get; set; } = "";

    /// <summary>Access token — короткоживучий: 15 хв.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Refresh token — 7 днів, зберігається в БД і в HttpOnly cookie.</summary>
    public int RefreshTokenDays { get; set; } = 7;
}

public interface IJwtTokenService
{
    /// <summary>Access token: sub (userId), unique_name (username), email, role[] — ролі дають авторизацію без звернення до БД.</summary>
    (string Token, DateTime ExpiresAt) GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles);

    /// <summary>Новий refresh token: криптостійкі 64 байти (сирий — клієнту в cookie) + запис з хешем для БД.</summary>
    (string RawToken, RefreshToken Entity) GenerateRefreshToken(string userId, string? ipAddress);

    /// <summary>Перевірити access token (підпис, issuer, audience, строк дії).</summary>
    Task<ClaimsPrincipal?> ValidateTokenAsync(string token);

    /// <summary>SHA-256 refresh-токена (hex) — так він зберігається й шукається в БД.</summary>
    string Hash(string rawToken);
}

public sealed class JwtTokenService(IOptions<JwtSettings> options, TimeProvider clock) : IJwtTokenService
{
    private readonly JwtSettings _settings = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    private SymmetricSecurityKey Key => new(Encoding.UTF8.GetBytes(_settings.SecretKey));

    public (string Token, DateTime ExpiresAt) GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_settings.AccessTokenMinutes);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName!),
            new(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        claims.AddRange(roles.Select(r => new Claim("role", r)));

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(Key, SecurityAlgorithms.HmacSha256)
        });
        return (token, expires);
    }

    public (string RawToken, RefreshToken Entity) GenerateRefreshToken(string userId, string? ipAddress)
    {
        var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
        var now = clock.GetUtcNow().UtcDateTime;
        return (raw, new RefreshToken
        {
            UserId = userId,
            TokenHash = Hash(raw),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_settings.RefreshTokenDays),
            CreatedByIp = ipAddress
        });
    }

    public async Task<ClaimsPrincipal?> ValidateTokenAsync(string token)
    {
        var result = await _handler.ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = _settings.Issuer,
            ValidAudience = _settings.Audience,
            IssuerSigningKey = Key,
            ClockSkew = TimeSpan.FromSeconds(30)
        });
        return result.IsValid ? new ClaimsPrincipal(result.ClaimsIdentity) : null;
    }

    public string Hash(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
