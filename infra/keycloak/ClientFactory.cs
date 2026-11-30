using Pulumi;
using Pulumi.Keycloak.OpenId;

namespace CinemaKeycloak;

/// <summary>
/// Фабрика clients: один метод — один тип OAuth 2.0 flow, щоб усі clients realm-у були однаково налаштовані.
/// Спільне (audience mappers) — у методах розширення <see cref="ClientExtensions"/>.
/// </summary>
public sealed class ClientFactory(Output<string> realmId, CustomResourceOptions options)
{
    /// <summary>Authorization Code Flow для людини за браузером (Postman — confidential з секретом, PKCE S256).</summary>
    public Client AuthorizationCode(string clientId, string name, string[] redirectUris, bool publicClient = false) =>
        new(clientId, new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = name,
            Enabled = true,
            AccessType = publicClient ? "PUBLIC" : "CONFIDENTIAL",
            StandardFlowEnabled = true,            // Authorization Code
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = false,
            PkceCodeChallengeMethod = "S256",       // PKCE: обов'язковий для public client, бажаний і для confidential
            ValidRedirectUris = redirectUris,
            WebOrigins = ["+"]
        }, options);

    /// <summary>Client Credentials Flow для сервісу (Aggregator): service account без користувача.</summary>
    public Client ClientCredentials(string clientId, string name) =>
        new(clientId, new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = name,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = false,
            ServiceAccountsEnabled = true          // grant_type=client_credentials
        }, options);

    /// <summary>
    /// Тестовий CLI-клієнт (лише розробка): Resource Owner Password для автоматичної перевірки матриці доступів скриптом.
    /// У продукті такого клієнта немає — користувачі входять через Authorization Code.
    /// </summary>
    public Client DevPasswordClient(string clientId) =>
        new(clientId, new ClientArgs
        {
            RealmId = realmId,
            ClientId = clientId,
            Name = "Dev CLI (password grant, лише для тестів)",
            Enabled = true,
            AccessType = "PUBLIC",
            StandardFlowEnabled = false,
            DirectAccessGrantsEnabled = true
        }, options);

    /// <summary>
    /// Resource Server мікросервісу: confidential client з увімкненою Authorization (Authorization Services).
    /// Permission Evaluation — ENFORCING, рішення AFFIRMATIVE (достатньо однієї політики, що дозволяє).
    /// </summary>
    public Client ResourceServer(ResourceServerSpec spec) =>
        new(spec.ClientId, new ClientArgs
        {
            RealmId = realmId,
            ClientId = spec.ClientId,
            Name = spec.Description,
            Enabled = true,
            AccessType = "CONFIDENTIAL",
            StandardFlowEnabled = false,
            ServiceAccountsEnabled = true,          // обов'язково для Authorization Services
            Authorization = new Pulumi.Keycloak.OpenId.Inputs.ClientAuthorizationArgs
            {
                PolicyEnforcementMode = "ENFORCING",
                DecisionStrategy = "AFFIRMATIVE",
                AllowRemoteResourceManagement = false,
                KeepDefaults = false                // без Default Policy / Resource / Permission
            }
        }, options);
}

/// <summary>Спільні налаштування clients: audience mappers (aud у токені = Resource Server, який його приймає).</summary>
public static class ClientExtensions
{
    /// <summary>Додати в access token audience Resource Server-ів — мікросервіс перевіряє Audience = свій clientId.</summary>
    public static T WithAudiences<T>(this T client, Output<string> realmId, IEnumerable<string> audiences, CustomResourceOptions options)
        where T : Client
    {
        foreach (var audience in audiences)
            _ = new AudienceProtocolMapper($"{client.GetResourceName()}-aud-{audience}", new AudienceProtocolMapperArgs
            {
                RealmId = realmId,
                ClientId = client.Id,
                Name = $"audience {audience}",
                IncludedClientAudience = audience,
                AddToAccessToken = true,
                AddToIdToken = false
            }, options);
        return client;
    }
}
