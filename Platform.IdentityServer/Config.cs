using Duende.IdentityServer;
using Duende.IdentityServer.Models;

namespace Platform.IdentityServer;

/// <summary>
/// Лаб. 09, Частина 2: ресурси й клієнти IdentityServer. Під час старту <see cref="SeedData"/> переносить їх у ConfigurationDbContext
/// (таблиці Clients, ClientSecrets, ApiResources, ApiScopes, IdentityResources) — далі IdentityServer читає їх з БД.
/// </summary>
public static class Config
{
    /// <summary>Публічна адреса IdentityServer (issuer токенів і Authority в мікросервісах).</summary>
    public const string DefaultIssuer = "http://localhost:5010";

    public static IEnumerable<IdentityResource> IdentityResources =>
    [
        new IdentityResources.OpenId(),
        new IdentityResources.Profile(),
        new IdentityResources.Email(),
        new IdentityResource("roles", "Ролі користувача", ["role"])
    ];

    /// <summary>
    /// Гранульовані scopes — окремий дозвіл на читання й зміну кожного ресурсу (fine-grained, а не «все або нічого»).
    /// Мікросервіс зіставляє permission ендпоінта зі scope: bookings:read ← bookings.read, будь-яка зміна ← bookings.write.
    /// </summary>
    public static IEnumerable<ApiScope> ApiScopes =>
    [
        new("bookings.read", "Бронювання: читання"),
        new("bookings.write", "Бронювання: створення та зміна"),
        new("movies.read", "Каталог: читання"),
        new("movies.write", "Каталог: зміна"),
        new("reviews.read", "Відгуки: читання"),
        new("reviews.write", "Відгуки: зміна"),
        new("payments.read", "Платежі: читання"),
        new("payments.write", "Платежі: проведення й повернення")
    ];

    /// <summary>
    /// ApiResource на кожен мікросервіс: його ім'я потрапляє в aud токена, і сервіс перевіряє Audience = своє ім'я
    /// (orders_api / products_api з методички = booking_api / catalog_api у нашому домені).
    /// </summary>
    public static IEnumerable<ApiResource> ApiResources =>
    [
        new("booking_api", "Cinema Booking API") { Scopes = { "bookings.read", "bookings.write" }, UserClaims = { "role" } },
        new("catalog_api", "Cinema Catalog API") { Scopes = { "movies.read", "movies.write" }, UserClaims = { "role" } },
        new("reviews_api", "Cinema Reviews API") { Scopes = { "reviews.read", "reviews.write" }, UserClaims = { "role" } },
        new("payments_api", "Cinema Payments API") { Scopes = { "payments.read", "payments.write" }, UserClaims = { "role" } }
    ];

    private static readonly string[] UserScopes =
    [
        IdentityServerConstants.StandardScopes.OpenId, IdentityServerConstants.StandardScopes.Profile, IdentityServerConstants.StandardScopes.Email,
        "roles", "bookings.read", "bookings.write", "movies.read", "movies.write", "reviews.read", "reviews.write"
    ];

    public static IEnumerable<Client> Clients(IConfiguration config) =>
    [
        // Postman — Authorization Code (confidential client із секретом), refresh tokens через offline_access
        new Client
        {
            ClientId = "postman",
            ClientName = "Postman (Authorization Code)",
            AllowedGrantTypes = GrantTypes.Code,
            ClientSecrets = { new Secret((config["Clients:Postman:Secret"] ?? "postman-secret").Sha256()) },
            RedirectUris = { "https://oauth.pstmn.io/v1/callback" },
            PostLogoutRedirectUris = { "https://oauth.pstmn.io/v1/callback" },
            AllowedScopes = [.. UserScopes, "payments.read", "payments.write"],
            AllowOfflineAccess = true,
            RequirePkce = true,              // Postman підтримує PKCE — вимагаємо і від конфіденційного клієнта
            AccessTokenLifetime = 900
        },

        // Aggregator — Client Credentials (service-to-service, без user context: у токені немає sub)
        new Client
        {
            ClientId = "aggregator_service",
            ClientName = "Platform Aggregator (M2M)",
            AllowedGrantTypes = GrantTypes.ClientCredentials,
            ClientSecrets = { new Secret((config["Clients:Aggregator:Secret"] ?? "aggregator_secret").Sha256()) },
            AllowedScopes = { "bookings.read", "movies.read", "reviews.read" },
            AccessTokenLifetime = 900
        },

        // Swagger UI — public client: без секрету, тому PKCE ОБОВ'ЯЗКОВИЙ (без code_challenge запит відхиляється)
        new Client
        {
            ClientId = "swagger",
            ClientName = "Swagger UI (public, PKCE)",
            AllowedGrantTypes = GrantTypes.Code,
            RequirePkce = true,
            RequireClientSecret = false,
            RedirectUris =
            {
                "http://localhost:5093/swagger/oauth2-redirect.html",   // booking-api
                "http://localhost:5024/swagger/oauth2-redirect.html",   // catalog-api
                "http://localhost:5085/swagger/oauth2-redirect.html"    // payments-api
            },
            AllowedCorsOrigins = { "http://localhost:5093", "http://localhost:5024", "http://localhost:5085" },
            AllowedScopes = [.. UserScopes],
            AccessTokenLifetime = 900
        }
    ];
}
