using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Platform.ServiceDefaults.Security;

/// <summary>Імена схем автентифікації платформи — по одній на кожен Identity Provider лабораторної.</summary>
public static class PlatformAuthSchemes
{
    /// <summary>Частина 1: власний Auth Service (ASP.NET Identity + JWT, HMAC-SHA256).</summary>
    public const string AuthService = "AuthService";

    /// <summary>Частина 2: Duende IdentityServer (OAuth 2.0 / OIDC, ключі з discovery document).</summary>
    public const string IdentityServer = "IdentityServer";

    /// <summary>Частина 3: Keycloak (realm, ключі з OIDC discovery через service discovery Aspire).</summary>
    public const string Keycloak = "Keycloak";

    /// <summary>Схема за замовчуванням: за claim <c>iss</c> токена пересилає перевірку в одну з трьох схем вище.</summary>
    public const string Bearer = "Bearer";
}

/// <summary>Чиї токени й з якою audience приймає сервіс.</summary>
/// <param name="IdentityServerAudience">ApiResource IdentityServer (напр. booking_api); null — audience не перевіряється.</param>
/// <param name="KeycloakAudience">Resource Server у Keycloak (напр. booking-api); null — audience не перевіряється.</param>
public sealed record PlatformAuthOptions(string? IdentityServerAudience, string? KeycloakAudience);

public static class PlatformAuthExtensions
{
    /// <summary>
    /// JWT Bearer для трьох Identity Provider-ів одночасно. Мікросервіс валідує токен НЕЗАЛЕЖНО (підпис, issuer, audience, строк дії)
    /// і НЕ звертається до IdP на кожен запит: ключ Auth Service — спільний секрет, ключі IdentityServer і Keycloak
    /// завантажуються один раз із /.well-known/openid-configuration і кешуються.
    /// </summary>
    /// <remarks>
    /// Конфігурація (AppHost передає змінними середовища):
    /// <c>Authentication:AuthService:Issuer / Audience / SecretKey</c>, <c>Authentication:IdentityServer:Authority</c>,
    /// <c>Authentication:Keycloak:Realm</c>.
    /// </remarks>
    public static AuthenticationBuilder AddPlatformAuthentication(this IHostApplicationBuilder builder, PlatformAuthOptions options)
    {
        var config = builder.Configuration.GetSection("Authentication");
        var authIssuer = config["AuthService:Issuer"] ?? "cinema-auth";
        var authAudience = config["AuthService:Audience"] ?? "cinema-platform";
        var secret = config["AuthService:SecretKey"];
        var identityServerAuthority = config["IdentityServer:Authority"] ?? "http://localhost:5010";
        var realm = config["Keycloak:Realm"] ?? "CinemaRealm";

        var auth = builder.Services.AddAuthentication(PlatformAuthSchemes.Bearer)
            .AddPolicyScheme(PlatformAuthSchemes.Bearer, "JWT (Auth Service / IdentityServer / Keycloak)", o =>
                o.ForwardDefaultSelector = ctx => SelectScheme(ctx.Request.Headers.Authorization.ToString(), authIssuer))

            // ---------- Частина 1: Auth Service (симетричний ключ, issuer cinema-auth) ----------
            .AddJwtBearer(PlatformAuthSchemes.AuthService, o =>
            {
                o.MapInboundClaims = false;   // claims як у токені: sub, unique_name, role
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = authIssuer,
                    ValidAudience = authAudience,
                    IssuerSigningKey = string.IsNullOrEmpty(secret) ? null : new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                    ValidateIssuerSigningKey = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "unique_name",
                    RoleClaimType = "role",
                    AuthenticationType = PlatformAuthSchemes.AuthService
                };
            })

            // ---------- Частина 2: Duende IdentityServer (Authority + Audience = ApiResource) ----------
            .AddJwtBearer(PlatformAuthSchemes.IdentityServer, o =>
            {
                o.Authority = identityServerAuthority;
                o.RequireHttpsMetadata = false;   // у розробці IdentityServer — HTTP
                o.MapInboundClaims = false;
                o.Audience = options.IdentityServerAudience;
                o.TokenValidationParameters.ValidateAudience = options.IdentityServerAudience is not null;
                o.TokenValidationParameters.NameClaimType = "name";
                o.TokenValidationParameters.RoleClaimType = "role";
                o.TokenValidationParameters.AuthenticationType = PlatformAuthSchemes.IdentityServer;
            })

            // ---------- Частина 3: Keycloak через Aspire (service discovery «keycloak», realm) ----------
            .AddKeycloakJwtBearer("keycloak", realm, PlatformAuthSchemes.Keycloak, o =>
            {
                o.RequireHttpsMetadata = false;   // Keycloak у розробці — HTTP
                o.MapInboundClaims = false;
                o.Audience = options.KeycloakAudience;
                o.TokenValidationParameters.ValidateAudience = options.KeycloakAudience is not null;
                o.TokenValidationParameters.NameClaimType = "preferred_username";
                o.TokenValidationParameters.AuthenticationType = PlatformAuthSchemes.Keycloak;
            });

        return auth;
    }

    /// <summary>Вибір схеми за issuer НЕВАЛІДОВАНОГО токена — лише маршрутизація; підпис перевіряє обрана схема.</summary>
    public static string SelectScheme(string authorizationHeader, string authServiceIssuer)
    {
        const string prefix = "Bearer ";
        if (!authorizationHeader.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return PlatformAuthSchemes.AuthService;   // токена немає — будь-яка схема поверне 401
        var token = authorizationHeader[prefix.Length..].Trim();
        var handler = new JsonWebTokenHandler();
        if (!handler.CanReadToken(token)) return PlatformAuthSchemes.AuthService;

        var issuer = handler.ReadJsonWebToken(token).Issuer ?? "";
        if (issuer == authServiceIssuer) return PlatformAuthSchemes.AuthService;
        return issuer.Contains("/realms/", StringComparison.Ordinal) ? PlatformAuthSchemes.Keycloak : PlatformAuthSchemes.IdentityServer;
    }
}
