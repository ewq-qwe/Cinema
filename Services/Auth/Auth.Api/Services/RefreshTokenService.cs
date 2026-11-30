using Auth.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Services;

public enum RefreshOutcome { Ok, NotFound, Expired, Revoked, ReuseDetected }

/// <summary>Видача, ротація й відкликання refresh-токенів (таблиця RefreshTokens).</summary>
public sealed class RefreshTokenService(ApplicationDbContext db, IJwtTokenService jwt, ILogger<RefreshTokenService> logger)
{
    /// <summary>Новий refresh token для користувача (login).</summary>
    public async Task<string> IssueAsync(string userId, string? ip, CancellationToken ct)
    {
        var (raw, entity) = jwt.GenerateRefreshToken(userId, ip);
        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);
        return raw;
    }

    /// <summary>
    /// Rotation: старий токен відкликається (ReasonRevoked = "Replaced", ReplacedByTokenHash = новий), видається новий.
    /// Повторне використання ВЖЕ відкликаного токена — ознака викрадення: відкликаються всі активні токени користувача.
    /// </summary>
    public async Task<(RefreshOutcome Outcome, ApplicationUser? User, string? NewRawToken)> RotateAsync(string rawToken, string? ip, CancellationToken ct)
    {
        var hash = jwt.Hash(rawToken);
        var token = await db.RefreshTokens.Include(t => t.User).SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null) return (RefreshOutcome.NotFound, null, null);

        if (token.IsRevoked)
        {
            await RevokeAllAsync(token.UserId, ip, "Reuse of revoked token", ct);
            logger.LogWarning("Refresh token reuse detected for user {UserId}: all active tokens revoked", token.UserId);
            return (RefreshOutcome.ReuseDetected, token.User, null);
        }
        if (token.IsExpired) return (RefreshOutcome.Expired, token.User, null);

        var (raw, replacement) = jwt.GenerateRefreshToken(token.UserId, ip);
        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = ip;
        token.ReasonRevoked = "Replaced";
        token.ReplacedByTokenHash = replacement.TokenHash;
        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Refresh token rotated for user {UserId}", token.UserId);
        return (RefreshOutcome.Ok, token.User, raw);
    }

    /// <summary>Відкликати один токен (revoke-token, logout). false — токена немає або він уже неактивний.</summary>
    public async Task<bool> RevokeAsync(string rawToken, string? ip, string reason, string? expectedUserId, CancellationToken ct)
    {
        var hash = jwt.Hash(rawToken);
        var token = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null || !token.IsActive) return false;
        if (expectedUserId is not null && token.UserId != expectedUserId) return false;   // чужий токен не відкликаємо
        token.RevokedAt = DateTime.UtcNow;
        token.RevokedByIp = ip;
        token.ReasonRevoked = reason;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Відкликати всі активні токени (скидання / зміна пароля, виявлення повторного використання).</summary>
    public async Task<int> RevokeAllAsync(string userId, string? ip, string reason, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var active = await db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now).ToListAsync(ct);
        foreach (var t in active)
        {
            t.RevokedAt = now;
            t.RevokedByIp = ip;
            t.ReasonRevoked = reason;
        }
        await db.SaveChangesAsync(ct);
        return active.Count;
    }

    public Task<List<RefreshToken>> HistoryAsync(string userId, CancellationToken ct) =>
        db.RefreshTokens.AsNoTracking().Where(t => t.UserId == userId).OrderByDescending(t => t.CreatedAt).ToListAsync(ct);
}
