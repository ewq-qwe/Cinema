using System.Security.Claims;
using Auth.Api.Contracts;
using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Auth.Api.Controllers;

/// <summary>
/// Користувачі й ролі. Admin-ендпоінти — [Authorize(Roles = "Admin")]; owner-ендпоінти дозволені власнику
/// (sub з токена = {id}) або адміністратору. Ролі беруться з JWT — без звернення до БД на кожну перевірку.
/// </summary>
[ApiController]
[Route("users")]
[Authorize]
[Produces("application/json")]
public sealed class UsersController(UserManager<ApplicationUser> users, RoleManager<IdentityRole> roles,
    RefreshTokenService refreshTokens, ILogger<UsersController> logger) : ControllerBase
{
    /// <summary>Список користувачів (Admin).</summary>
    [HttpGet]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll(CancellationToken ct)
    {
        var all = await users.Users.AsNoTracking().OrderBy(u => u.UserName).ToListAsync(ct);
        var result = new List<UserDto>(all.Count);
        foreach (var u in all) result.Add(ToDto(u, await users.GetRolesAsync(u)));
        return Ok(result);
    }

    /// <summary>Дані користувача (власник або Admin).</summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<UserDto>> GetById(string id)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();
        var user = await users.FindByIdAsync(id);
        return user is null ? NotFound() : Ok(ToDto(user, await users.GetRolesAsync(user)));
    }

    /// <summary>Оновити профіль (власник або Admin).</summary>
    [HttpPut("{id}")]
    public async Task<ActionResult<UserDto>> Update(string id, UpdateUserRequest request)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        user.FullName = request.FullName;
        user.PhoneNumber = request.PhoneNumber;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded) return BadRequest(result.Errors);
        return Ok(ToDto(user, await users.GetRolesAsync(user)));
    }

    /// <summary>Видалити користувача (Admin). Refresh-токени видаляються каскадно.</summary>
    [HttpDelete("{id}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(string id)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        await users.DeleteAsync(user);
        logger.LogInformation("User {UserId} deleted by {AdminId}", id, User.FindFirstValue("sub"));
        return NoContent();
    }

    /// <summary>Історія refresh-токенів (власник або Admin): коли видано, ким / чому відкликано.</summary>
    [HttpGet("{id}/refresh-tokens")]
    public async Task<ActionResult<IReadOnlyList<RefreshTokenDto>>> RefreshTokens(string id, CancellationToken ct)
    {
        if (!IsOwnerOrAdmin(id)) return Forbid();
        var history = await refreshTokens.HistoryAsync(id, ct);
        return Ok(history.Select(t => new RefreshTokenDto(t.Id, t.CreatedAt, t.ExpiresAt, t.CreatedByIp, t.RevokedAt, t.ReasonRevoked, t.IsActive)).ToList());
    }

    /// <summary>Ролі користувача (будь-який автентифікований).</summary>
    [HttpGet("{id}/roles")]
    public async Task<ActionResult<IList<string>>> GetRoles(string id)
    {
        var user = await users.FindByIdAsync(id);
        return user is null ? NotFound() : Ok(await users.GetRolesAsync(user));
    }

    /// <summary>Призначити роль (Admin). Нова роль потрапить у наступний access token.</summary>
    [HttpPost("{id}/roles")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> AddRole(string id, AssignRoleRequest request)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (!await roles.RoleExistsAsync(request.Role)) return Problem($"Ролі «{request.Role}» немає.", statusCode: 400);
        var result = await users.AddToRoleAsync(user, request.Role);
        return result.Succeeded ? NoContent() : Problem(string.Join("; ", result.Errors.Select(e => e.Description)), statusCode: 409);
    }

    /// <summary>Забрати роль (Admin).</summary>
    [HttpDelete("{id}/roles/{role}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> RemoveRole(string id, string role)
    {
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var result = await users.RemoveFromRoleAsync(user, role);
        return result.Succeeded ? NoContent() : Problem(string.Join("; ", result.Errors.Select(e => e.Description)), statusCode: 400);
    }

    /// <summary>Власник (sub з токена) або Admin.</summary>
    private bool IsOwnerOrAdmin(string id) => User.FindFirstValue("sub") == id || User.IsInRole(Roles.Admin);

    public static UserDto ToDto(ApplicationUser u, IEnumerable<string> userRoles) =>
        new(u.Id, u.UserName!, u.Email, u.EmailConfirmed, u.FullName, u.PhoneNumber, userRoles.ToList(), u.CreatedAt,
            u.LockoutEnd is { } end && end > DateTimeOffset.UtcNow);
}
