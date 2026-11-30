using System.Security.Claims;
using System.Text;
using Auth.Api.Contracts;
using Auth.Api.Data;
using Auth.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Auth.Api.Controllers;

/// <summary>Реєстрація, вхід, токени, підтвердження email і відновлення пароля (таблиця 2 методички).</summary>
[ApiController]
[Route("auth")]
[Produces("application/json")]
public sealed class AuthController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IJwtTokenService jwt,
    RefreshTokenService refreshTokens,
    IEmailSender email,
    IOptions<JwtSettings> jwtOptions,
    ILogger<AuthController> logger) : ControllerBase
{
    public const string RefreshCookie = "refreshToken";

    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();

    /// <summary>Реєстрація: роль User, лист із токеном підтвердження. Увійти можна лише після підтвердження email.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct)
    {
        var user = new ApplicationUser { UserName = request.Username, Email = request.Email, FullName = request.FullName };
        var result = await users.CreateAsync(user, request.Password);
        if (!result.Succeeded) return IdentityProblem(result);

        await users.AddToRoleAsync(user, Roles.User);
        await SendVerificationAsync(user, ct);
        logger.LogInformation("User {UserId} ({UserName}) registered, verification email sent", user.Id, user.UserName);
        return CreatedAtAction(nameof(UsersController.GetById), "Users", new { id = user.Id },
            new { user.Id, user.UserName, user.Email, message = "Підтвердьте email — лист надіслано." });
    }

    /// <summary>Вхід: access token (15 хв) у тілі, refresh token (7 днів) — у HttpOnly cookie. Непідтверджений email → 403.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TokenResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = request.Login.Contains('@') ? await users.FindByEmailAsync(request.Login) : await users.FindByNameAsync(request.Login);
        if (user is null) return Problem("Невірний логін або пароль.", statusCode: StatusCodes.Status401Unauthorized);

        // lockoutOnFailure: 5 невдалих спроб → блокування (налаштування AddIdentity)
        var check = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return Problem("Обліковий запис тимчасово заблоковано після невдалих спроб входу.", statusCode: StatusCodes.Status403Forbidden);
        if (check.IsNotAllowed || !user.EmailConfirmed)
            return Problem("Email не підтверджено. Перевірте пошту або запросіть лист повторно.", statusCode: StatusCodes.Status403Forbidden);
        if (!check.Succeeded)
            return Problem("Невірний логін або пароль.", statusCode: StatusCodes.Status401Unauthorized);

        var refresh = await refreshTokens.IssueAsync(user.Id, Ip, ct);
        SetRefreshCookie(refresh);
        logger.LogInformation("User {UserId} logged in", user.Id);
        return Ok(await TokenResponseAsync(user));
    }

    /// <summary>Новий access token за refresh token (rotation: старий відкликається, видається новий у cookie).</summary>
    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> RefreshToken(RefreshTokenRequest? request, CancellationToken ct)
    {
        var raw = Request.Cookies[RefreshCookie] ?? request?.RefreshToken;
        if (string.IsNullOrEmpty(raw)) return Problem("Refresh token відсутній.", statusCode: StatusCodes.Status401Unauthorized);

        var (outcome, user, newRaw) = await refreshTokens.RotateAsync(raw, Ip, ct);
        if (outcome != RefreshOutcome.Ok || user is null)
        {
            Response.Cookies.Delete(RefreshCookie, CookieOptions());
            return Problem(outcome switch
            {
                RefreshOutcome.Expired => "Refresh token прострочено — увійдіть знову.",
                RefreshOutcome.ReuseDetected => "Повторне використання відкликаного refresh token: усі сесії завершено.",
                _ => "Refresh token недійсний."
            }, statusCode: StatusCodes.Status401Unauthorized);
        }

        SetRefreshCookie(newRaw!);
        return Ok(await TokenResponseAsync(user));
    }

    /// <summary>Відкликати refresh token (з тіла або cookie). Чужий токен може відкликати лише Admin.</summary>
    [HttpPost("revoke-token")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RevokeToken(RefreshTokenRequest? request, CancellationToken ct)
    {
        var raw = request?.RefreshToken ?? Request.Cookies[RefreshCookie];
        if (string.IsNullOrEmpty(raw)) return Problem("Refresh token відсутній.", statusCode: StatusCodes.Status400BadRequest);

        var owner = User.IsInRole(Roles.Admin) ? null : CurrentUserId;
        if (!await refreshTokens.RevokeAsync(raw, Ip, "Revoked by user", owner, ct))
            return Problem("Токен не знайдено або він уже неактивний.", statusCode: StatusCodes.Status400BadRequest);
        if (raw == Request.Cookies[RefreshCookie]) Response.Cookies.Delete(RefreshCookie, CookieOptions());
        return NoContent();
    }

    /// <summary>Вихід: відкликати refresh token поточної сесії й видалити cookie. Access token доживає свої ≤15 хв.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        if (Request.Cookies[RefreshCookie] is { Length: > 0 } raw)
            await refreshTokens.RevokeAsync(raw, Ip, "Logout", CurrentUserId, ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        logger.LogInformation("User {UserId} logged out", CurrentUserId);
        return NoContent();
    }

    /// <summary>Підтвердити email. Токен одноразовий: після підтвердження security stamp змінюється — повторно він не спрацює.</summary>
    [HttpPost("verify-email")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request)
    {
        var user = await users.FindByIdAsync(request.UserId);
        if (user is null || user.EmailConfirmed)
            return Problem("Посилання недійсне або вже використане.", statusCode: StatusCodes.Status400BadRequest);

        var result = await users.ConfirmEmailAsync(user, Decode(request.Token));
        if (!result.Succeeded) return Problem("Посилання недійсне або прострочене.", statusCode: StatusCodes.Status400BadRequest);
        await users.UpdateSecurityStampAsync(user);   // одноразовість: інші видані токени цього користувача стають недійсними
        logger.LogInformation("User {UserId} confirmed email", user.Id);
        return NoContent();
    }

    /// <summary>Повторно надіслати лист підтвердження. Відповідь однакова для будь-якого email (без перебору користувачів).</summary>
    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ResendVerification(EmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: false })
        {
            await users.UpdateSecurityStampAsync(user);   // попереднє посилання перестає діяти
            await SendVerificationAsync(user, ct);
        }
        return Accepted(new { message = "Якщо обліковий запис існує й не підтверджений — лист надіслано." });
    }

    /// <summary>Запит на скидання пароля: лист із одноразовим токеном (дійсний <c>TokenLifespan</c>).</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public async Task<IActionResult> ForgotPassword(EmailRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is { EmailConfirmed: true })
        {
            var token = Encode(await users.GeneratePasswordResetTokenAsync(user));
            await email.SendAsync(user.Email!, "Скидання пароля «Кадр»",
                $"Щоб задати новий пароль, перейдіть: /reset-password?email={Uri.EscapeDataString(user.Email!)}&token={token}", token, ct);
        }
        return Accepted(new { message = "Якщо обліковий запис існує — лист для скидання пароля надіслано." });
    }

    /// <summary>Скинути пароль за токеном. Після скидання всі refresh tokens відкликаються (усі сесії завершуються).</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email);
        if (user is null) return Problem("Посилання недійсне або прострочене.", statusCode: StatusCodes.Status400BadRequest);

        // ResetPasswordAsync змінює security stamp — той самий токен удруге не спрацює (одноразовий)
        var result = await users.ResetPasswordAsync(user, Decode(request.Token), request.NewPassword);
        if (!result.Succeeded) return IdentityProblem(result);

        var revoked = await refreshTokens.RevokeAllAsync(user.Id, Ip, "Password reset", ct);
        logger.LogInformation("User {UserId} reset password, {Revoked} refresh tokens revoked", user.Id, revoked);
        return NoContent();
    }

    /// <summary>Змінити пароль (потрібен поточний). Усі refresh tokens відкликаються.</summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(CurrentUserId!);
        if (user is null) return Unauthorized();
        var result = await users.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded) return IdentityProblem(result);

        await refreshTokens.RevokeAllAsync(user.Id, Ip, "Password changed", ct);
        Response.Cookies.Delete(RefreshCookie, CookieOptions());
        logger.LogInformation("User {UserId} changed password", user.Id);
        return NoContent();
    }

    /// <summary>Хто я: claims поточного access token.</summary>
    [HttpGet("me")]
    [Authorize]
    public IActionResult Me() => Ok(User.Claims.GroupBy(c => c.Type).ToDictionary(g => g.Key, g => g.Select(c => c.Value).ToArray()));

    /// <summary>Development: «надіслані» листи mock-сервісу (токени підтвердження та скидання для ручної перевірки).</summary>
    [HttpGet("dev/outbox")]
    [AllowAnonymous]
    [ApiExplorerSettings(IgnoreApi = true)]
    public IActionResult Outbox([FromServices] IWebHostEnvironment env) =>
        env.IsDevelopment() && email is DevEmailSender dev ? Ok(dev.Outbox) : NotFound();

    private string? CurrentUserId => User.FindFirstValue("sub");

    private async Task SendVerificationAsync(ApplicationUser user, CancellationToken ct)
    {
        var token = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        await email.SendAsync(user.Email!, "Підтвердження email «Кадр»",
            $"Підтвердіть email: /verify-email?userId={user.Id}&token={token}", token, ct);
    }

    private async Task<TokenResponse> TokenResponseAsync(ApplicationUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var (token, expires) = jwt.GenerateAccessToken(user, roles);
        return new TokenResponse(token, "Bearer", expires, UsersController.ToDto(user, roles));
    }

    /// <summary>HttpOnly — недоступний JavaScript (захист від XSS); SameSite=Strict — не надсилається з чужих сайтів (CSRF); лише на /auth.</summary>
    private CookieOptions CookieOptions() => new()
    {
        HttpOnly = true,
        Secure = Request.IsHttps,
        SameSite = SameSiteMode.Strict,
        Path = "/auth"
    };

    private void SetRefreshCookie(string raw)
    {
        var options = CookieOptions();
        options.Expires = DateTimeOffset.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays);
        Response.Cookies.Append(RefreshCookie, raw, options);
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string Decode(string token)
    {
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token)); }
        catch (FormatException) { return ""; }
    }

    private ActionResult IdentityProblem(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError(error.Code, error.Description);
        return ValidationProblem(ModelState);
    }
}
