using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging.Abstractions;
using Platform.ServiceDefaults.Security;

namespace Auth.Tests;

/// <summary>Лаб. 09: локальна permission-based авторизація для токенів трьох Identity Provider-ів і вибір схеми за iss.</summary>
public class PermissionTests
{
    private static async Task<bool> Allowed(ClaimsPrincipal user, string permission)
    {
        var requirement = new PermissionRequirement(permission);
        var context = new AuthorizationHandlerContext([requirement], user, null);
        await new PermissionAuthorizationHandler(NullLogger<PermissionAuthorizationHandler>.Instance).HandleAsync(context);
        return context.HasSucceeded;
    }

    private static ClaimsPrincipal Principal(string scheme, params Claim[] claims) => new(new ClaimsIdentity(claims, scheme));

    /// <summary>RPT Keycloak менеджера — як у методичці (realm_access.roles = manager).</summary>
    private static ClaimsPrincipal KeycloakManager() => Principal(PlatformAuthSchemes.Keycloak,
        new Claim("sub", "user-123"),
        new Claim("authorization", """{"permissions":[{"rsname":"bookings","scopes":["bookings:read","bookings:update","bookings:approve"]}]}"""));

    [Theory]
    [InlineData("bookings:read", true)]
    [InlineData("bookings:update", true)]    // PUT /orders/{id} → 200
    [InlineData("bookings:approve", true)]
    [InlineData("bookings:delete", false)]   // DELETE /orders/{id} → 403
    [InlineData("bookings:create", false)]
    public async Task Keycloak_manager_permissions_come_from_authorization_claim(string permission, bool expected) =>
        Assert.Equal(expected, await Allowed(KeycloakManager(), permission));

    [Fact]
    public async Task IdentityServer_scope_read_grants_read_but_not_write()
    {
        var aggregator = Principal(PlatformAuthSchemes.IdentityServer, new Claim("client_id", "aggregator_service"),
            new Claim("scope", "bookings.read"), new Claim("scope", "movies.read"));

        Assert.True(await Allowed(aggregator, Permissions.Bookings.Read));
        Assert.False(await Allowed(aggregator, Permissions.Bookings.Delete));
        Assert.False(await Allowed(aggregator, Permissions.Payments.Read));
    }

    [Theory]
    [InlineData("User", "bookings:create", true)]
    [InlineData("User", "bookings:delete", false)]
    [InlineData("User", "payments:read", false)]   // платежі — лише admin
    [InlineData("Admin", "payments:refund", true)]
    public async Task Auth_service_roles_are_mapped_through_the_role_matrix(string role, string permission, bool expected) =>
        Assert.Equal(expected, await Allowed(Principal(PlatformAuthSchemes.AuthService, new Claim("role", role)), permission));

    [Fact]
    public async Task Roles_from_another_issuer_do_not_grant_permissions()
    {
        // Keycloak-токен з realm-роллю admin, але без RPT (немає authorization.permissions) — доступу немає
        var plainKeycloak = Principal(PlatformAuthSchemes.Keycloak, new Claim("role", "admin"));
        Assert.False(await Allowed(plainKeycloak, Permissions.Bookings.Read));
    }

    [Fact]
    public void Guest_has_only_movies_read_and_payments_only_admin()
    {
        Assert.Equal([Permissions.Movies.Read], Permissions.RoleMatrix["guest"]);
        foreach (var role in new[] { "manager", "user", "guest" })
            Assert.DoesNotContain(Permissions.RoleMatrix[role], p => p.StartsWith("payments:"));
    }

    [Theory]
    [InlineData("cinema-auth", PlatformAuthSchemes.AuthService)]
    [InlineData("http://localhost:5010", PlatformAuthSchemes.IdentityServer)]
    [InlineData("http://localhost:8080/realms/CinemaRealm", PlatformAuthSchemes.Keycloak)]
    public void Scheme_is_selected_by_token_issuer(string issuer, string expected)
    {
        var token = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(
            $$"""{"iss":"{{issuer}}","sub":"x"}""");
        Assert.Equal(expected, PlatformAuthExtensions.SelectScheme($"Bearer {token}", "cinema-auth"));
    }

    [Fact]
    public void Request_without_token_goes_to_a_scheme_that_returns_401() =>
        Assert.Equal(PlatformAuthSchemes.AuthService, PlatformAuthExtensions.SelectScheme("", "cinema-auth"));
}
