using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;

namespace Platform.ServiceDefaults.Security;

/// <summary>Вимога «у токені є permission X» (наприклад, bookings:delete).</summary>
public sealed class PermissionRequirement(string permission) : IAuthorizationRequirement
{
    public string Permission { get; } = permission;
}

/// <summary>
/// Позначка ендпоінта: потрібен конкретний permission. Політика з тим самим іменем реєструється в Program.cs сервісу
/// (<see cref="PlatformAuthExtensions.AddPermissionPolicies"/>). Без потрібного permission — 403, без токена — 401.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string permission) : base(policy: permission) => Permission = permission;

    public string Permission { get; }
}

/// <summary>
/// Локальна перевірка permission у мікросервісі — без звернення до Identity Provider на кожен запит.
/// Джерело permissions залежить від того, хто видав токен:
/// <list type="bullet">
/// <item><b>Keycloak</b> (Частина 3): claim <c>authorization</c> = <c>{"permissions":[{"rsname":"booking-api","scopes":["bookings:read",…]}]}</c>
///       — RPT з Permission Policies realm-у (infra/keycloak);</item>
/// <item><b>IdentityServer</b> (Частина 2): claim <c>scope</c>; permission покривається scope <c>bookings.read</c> / <c>bookings.write</c>;</item>
/// <item><b>Auth Service</b> (Частина 1): ролі в JWT (Admin / User) за матрицею <see cref="Permissions.RoleMatrix"/>.</item>
/// </list>
/// </summary>
public sealed class PermissionAuthorizationHandler(ILogger<PermissionAuthorizationHandler> logger) : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var user = context.User;
        if (user.Identity?.IsAuthenticated != true) return Task.CompletedTask;

        var scheme = user.Identity.AuthenticationType;
        var granted = scheme switch
        {
            PlatformAuthSchemes.Keycloak => KeycloakPermissions(user).Contains(requirement.Permission),
            PlatformAuthSchemes.IdentityServer => OAuthScopes(user).Contains(Permissions.OAuthScopeFor(requirement.Permission)),
            PlatformAuthSchemes.AuthService => RolePermissions(user).Contains(requirement.Permission),
            _ => false
        };

        if (granted)
            context.Succeed(requirement);
        else
            logger.LogInformation("Permission {Permission} denied for {Subject} ({Scheme})",
                requirement.Permission, user.FindFirstValue("sub") ?? user.FindFirstValue("client_id"), scheme);
        return Task.CompletedTask;
    }

    /// <summary>Keycloak RPT: authorization.permissions[*].scopes.</summary>
    public static HashSet<string> KeycloakPermissions(ClaimsPrincipal user)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        var authClaim = user.FindFirst("authorization")?.Value;
        if (authClaim is null) return result;
        using var doc = JsonDocument.Parse(authClaim);
        if (!doc.RootElement.TryGetProperty("permissions", out var permissions)) return result;
        foreach (var p in permissions.EnumerateArray())
            if (p.TryGetProperty("scopes", out var scopes))
                foreach (var s in scopes.EnumerateArray())
                    if (s.GetString() is { } scope) result.Add(scope);
        return result;
    }

    /// <summary>OAuth 2.0 scopes: масив «scope» (IdentityServer) або рядок через пробіл.</summary>
    public static HashSet<string> OAuthScopes(ClaimsPrincipal user) =>
        user.FindAll("scope").SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToHashSet(StringComparer.Ordinal);

    /// <summary>Ролі Auth Service → permissions за матрицею.</summary>
    public static HashSet<string> RolePermissions(ClaimsPrincipal user) =>
        user.FindAll("role")
            .SelectMany(r => Permissions.RoleMatrix.TryGetValue(r.Value, out var p) ? p : [])
            .ToHashSet(StringComparer.Ordinal);
}

/// <summary>Scope-based політика (Частина 2): токен IdentityServer містить потрібний scope — напр., gRPC-виклик Aggregator з Client Credentials.</summary>
public sealed class ScopeRequirement(string scope) : IAuthorizationRequirement
{
    public string Scope { get; } = scope;
}

public sealed class ScopeAuthorizationHandler : AuthorizationHandler<ScopeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ScopeRequirement requirement)
    {
        if (PermissionAuthorizationHandler.OAuthScopes(context.User).Contains(requirement.Scope))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
