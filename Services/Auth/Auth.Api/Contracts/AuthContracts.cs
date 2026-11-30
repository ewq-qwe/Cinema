using System.ComponentModel.DataAnnotations;

namespace Auth.Api.Contracts;

public sealed record RegisterRequest(
    [Required, StringLength(50, MinimumLength = 3)] string Username,
    [Required, EmailAddress] string Email,
    [Required] string Password,
    [StringLength(150)] string? FullName);

public sealed record LoginRequest([Required] string Login, [Required] string Password);

/// <summary>Refresh token у тілі — запасний варіант для клієнтів без cookie; основний канал — HttpOnly cookie.</summary>
public sealed record RefreshTokenRequest(string? RefreshToken);

public sealed record VerifyEmailRequest([Required] string UserId, [Required] string Token);

public sealed record EmailRequest([Required, EmailAddress] string Email);

public sealed record ResetPasswordRequest(
    [Required, EmailAddress] string Email,
    [Required] string Token,
    [Required] string NewPassword);

public sealed record ChangePasswordRequest([Required] string CurrentPassword, [Required] string NewPassword);

public sealed record UpdateUserRequest([StringLength(150)] string? FullName, [Phone] string? PhoneNumber);

public sealed record AssignRoleRequest([Required] string Role);

/// <summary>Відповідь login / refresh: access token у ТІЛІ, refresh — лише в HttpOnly cookie.</summary>
public sealed record TokenResponse(string AccessToken, string TokenType, DateTime ExpiresAt, UserDto User);

public sealed record UserDto(string Id, string UserName, string? Email, bool EmailConfirmed, string? FullName, string? PhoneNumber,
    IReadOnlyList<string> Roles, DateTime CreatedAt, bool LockedOut);

public sealed record RefreshTokenDto(Guid Id, DateTime CreatedAt, DateTime ExpiresAt, string? CreatedByIp,
    DateTime? RevokedAt, string? ReasonRevoked, bool IsActive);
