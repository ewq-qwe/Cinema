using System.Collections.Immutable;
using CinemaKeycloak;
using Pulumi;
using Pulumi.Keycloak;
using Pulumi.Keycloak.Inputs;
using Pulumi.Keycloak.OpenId;
using Pulumi.Keycloak.OpenId.Inputs;

// Лаб. 09, Частина 3: увесь realm Keycloak — декларативно, як код. `pulumi preview` показує план, `pulumi up` застосовує,
// `pulumi destroy` прибирає. Ролі визначаються в Keycloak ОДИН раз, а permissions перевіряє кожен мікросервіс ЛОКАЛЬНО
// (claim authorization.permissions у RPT → [RequirePermission] на ендпоінті).
return await Deployment.RunAsync(() =>
{
    var config = new Pulumi.Config();
    var keycloakConfig = new Pulumi.Config("keycloak");
    var realmName = config.Get("realm") ?? "CinemaRealm";
    var keycloakUrl = keycloakConfig.Get("url") ?? "http://localhost:8080";
    var temporaryPasswords = config.GetBoolean("temporaryPasswords") ?? true;
    var userPassword = config.GetSecret("userPassword") ?? Output.CreateSecret("Kadr-Test-2026!");

    // Provider з admin credentials master-realm (admin-cli). Пароль — секрет конфігурації або KEYCLOAK_PASSWORD
    var provider = new Provider("keycloak", new ProviderArgs
    {
        Url = keycloakUrl,
        ClientId = keycloakConfig.Get("clientId") ?? "admin-cli",
        Username = keycloakConfig.Get("username") ?? "admin",
        Password = keycloakConfig.GetSecret("password") ?? Output.CreateSecret(Environment.GetEnvironmentVariable("KEYCLOAK_PASSWORD") ?? ""),
        Realm = "master",
        InitialLogin = false
    });
    var opts = new CustomResourceOptions { Provider = provider };

    // ---------- Realm ----------
    var realm = new Realm("cinema-realm", new RealmArgs
    {
        RealmName = realmName,
        DisplayName = "Кінотеатр «Кадр»",
        Enabled = true,
        RegistrationAllowed = true,
        ResetPasswordAllowed = true,
        RememberMe = true,
        VerifyEmail = false,
        LoginTheme = "keycloak",
        AccountTheme = "keycloak.v3",
        AccessTokenLifespan = "15m",
        SsoSessionIdleTimeout = "30m",
        DefaultSignatureAlgorithm = "RS256"
    }, opts);
    var realmId = realm.Id;

    // ---------- Realm-ролі ----------
    var roles = AccessMatrix.Roles.ToDictionary(r => r, r => new Role($"role-{r}", new RoleArgs
    {
        RealmId = realmId,
        Name = r,
        Description = $"Роль {r} (таблиця 7)"
    }, opts));

    // ---------- Resource Servers: scopes, ресурс, role policies, scope permissions ----------
    var clients = new ClientFactory(realmId, opts);
    var serviceReaderRoles = new List<Output<string>>();
    foreach (var rs in AccessMatrix.ResourceServers)
    {
        var server = clients.ResourceServer(rs);

        var scopes = rs.Scopes.ToDictionary(s => s, s => new ClientAuthorizationScope($"{rs.ClientId}-scope-{s.Replace(':', '-')}",
            new ClientAuthorizationScopeArgs
            {
                RealmId = realmId,
                ResourceServerId = server.ResourceServerId,
                Name = s,
                DisplayName = s
            }, opts));

        var resource = new ClientAuthorizationResource($"{rs.ClientId}-resource", new ClientAuthorizationResourceArgs
        {
            RealmId = realmId,
            ResourceServerId = server.ResourceServerId,
            Name = rs.Resource,
            DisplayName = rs.Description,
            Scopes = rs.Scopes,
            Type = $"urn:{rs.ClientId}:resources:{rs.Resource}"
        }, new CustomResourceOptions { Provider = provider, DependsOn = scopes.Values.ToArray<Resource>() });

        // Role policy на кожну роль: «користувач має realm-роль X»
        var policies = AccessMatrix.Roles.ToDictionary(r => r, r => new ClientRolePolicy($"{rs.ClientId}-policy-{r}", new ClientRolePolicyArgs
        {
            RealmId = realmId,
            ResourceServerId = server.ResourceServerId,
            Name = $"role-{r}",
            Type = "role",
            Logic = "POSITIVE",
            DecisionStrategy = "UNANIMOUS",
            Roles = { new ClientRolePolicyRoleArgs { Id = roles[r].Id, Required = true } }
        }, opts));

        // Scope permission на кожен scope: перелік ролей, яким scope дозволено (з матриці)
        foreach (var scope in rs.Scopes)
        {
            var allowed = AccessMatrix.Roles.Where(r => AccessMatrix.RoleScopes[r].Contains(scope)).ToArray();
            if (allowed.Length == 0) continue;
            _ = new ClientAuthorizationPermission($"{rs.ClientId}-permission-{scope.Replace(':', '-')}", new ClientAuthorizationPermissionArgs
            {
                RealmId = realmId,
                ResourceServerId = server.ResourceServerId,
                Name = $"{scope} permission",
                Description = $"{scope}: {string.Join(", ", allowed)}",
                Type = "scope",
                DecisionStrategy = "AFFIRMATIVE",
                Resources = { resource.Id },
                Scopes = { scopes[scope].Id },
                Policies = allowed.Select(r => policies[r].Id).ToArray()
            }, opts);
        }

        // Client-level роль для service accounts (читання ресурсу цього сервісу)
        var reader = new Role($"{rs.ClientId}-service-reader", new RoleArgs
        {
            RealmId = realmId,
            ClientId = server.Id,
            Name = "service-reader",
            Description = $"Service account може читати {rs.Resource}"
        }, opts);
        serviceReaderRoles.Add(reader.Id);
    }

    // Composite realm-роль, що групує client-level ролі всіх Resource Server-ів — для service account Aggregator
    var serviceReader = new Role("role-service-reader", new RoleArgs
    {
        RealmId = realmId,
        Name = "service-reader",
        Description = "Composite: читання бронювань, каталогу й платежів сервісами (M2M)",
        CompositeRoles = serviceReaderRoles
    }, opts);

    // ---------- Clients (factory pattern + extension methods) ----------
    var audiences = AccessMatrix.ResourceServers.Select(r => r.ClientId).ToArray();
    var postman = clients.AuthorizationCode("cinema.postman", "Postman (Authorization Code)", ["https://oauth.pstmn.io/v1/callback"])
        .WithAudiences(realmId, audiences, opts);
    var swagger = clients.AuthorizationCode("cinema.swagger", "Swagger UI (public, PKCE)",
            ["http://localhost:5093/swagger/oauth2-redirect.html", "http://localhost:5024/swagger/oauth2-redirect.html",
             "http://localhost:5085/swagger/oauth2-redirect.html"], publicClient: true)
        .WithAudiences(realmId, audiences, opts);
    var aggregator = clients.ClientCredentials("cinema.aggregator", "Platform Aggregator (Client Credentials)")
        .WithAudiences(realmId, ["booking-api", "catalog-api"], opts);
    _ = new ClientServiceAccountRealmRole("aggregator-service-reader", new ClientServiceAccountRealmRoleArgs
    {
        RealmId = realmId,
        ServiceAccountUserId = aggregator.ServiceAccountUserId,
        Role = serviceReader.Name
    }, opts);
    var cli = clients.DevPasswordClient("cinema.cli").WithAudiences(realmId, audiences, opts);

    // ---------- Тестові користувачі: по одному на роль, email підтверджено, тимчасовий пароль ----------
    var userIds = new Dictionary<string, Output<string>>();
    foreach (var (username, firstName, lastName, role) in AccessMatrix.Users)
    {
        var user = new User($"user-{username}", new UserArgs
        {
            RealmId = realmId,
            Username = username,
            Email = $"{username}@cinema.local",
            EmailVerified = true,
            FirstName = firstName,
            LastName = lastName,
            Enabled = true,
            InitialPassword = new UserInitialPasswordArgs { Value = userPassword, Temporary = temporaryPasswords }
        }, opts);
        _ = new UserRoles($"user-{username}-roles", new UserRolesArgs
        {
            RealmId = realmId,
            UserId = user.Id,
            RoleIds = { roles[role].Id },
            Exhaustive = false   // лишаються й default-roles realm-у
        }, opts);
        userIds[username] = user.Id;
    }

    var realmUrl = Output.Format($"{keycloakUrl}/realms/{realm.RealmName}");
    return new Dictionary<string, object?>
    {
        ["RealmUrl"] = realmUrl,
        ["TokenEndpoint"] = Output.Format($"{realmUrl}/protocol/openid-connect/token"),
        ["AdminConsoleUrl"] = Output.Format($"{keycloakUrl}/admin/master/console/#/{realm.RealmName}"),
        ["ClientIds"] = Output.All(postman.ClientId, swagger.ClientId, aggregator.ClientId, cli.ClientId)
            .Apply(ids => string.Join(", ", ids)),
        ["ClientSecrets"] = Output.Tuple(postman.ClientSecret, aggregator.ClientSecret)
            .Apply(t => ImmutableDictionary<string, string>.Empty.Add("cinema.postman", t.Item1).Add("cinema.aggregator", t.Item2)),
        ["ResourceServers"] = string.Join(", ", audiences),
        ["Users"] = string.Join(", ", AccessMatrix.Users.Select(u => $"{u.Username} ({u.Role})"))
    };
});
