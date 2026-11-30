namespace Platform.ServiceDefaults.Security;

/// <summary>
/// Лаб. 09: permissions (scopes Resource Servers у Keycloak) і матриця ролей — технічне завдання з таблиць 3.3.1–3.3.3,
/// перенесене на домен кінотеатру: orders-api → booking-api (бронювання), products-api → catalog-api (фільми), payments-api.
/// Рішення «пропустити чи відхилити» приймає кожен мікросервіс ЛОКАЛЬНО за цим переліком, без звернення до Identity Provider.
/// </summary>
public static class Permissions
{
    public static class Bookings
    {
        public const string Read = "bookings:read";
        public const string Create = "bookings:create";
        public const string Update = "bookings:update";
        public const string Delete = "bookings:delete";
        public const string Approve = "bookings:approve";
        public static readonly string[] All = [Read, Create, Update, Delete, Approve];
    }

    public static class Movies
    {
        public const string Read = "movies:read";
        public const string Create = "movies:create";
        public const string Update = "movies:update";
        public const string Delete = "movies:delete";
        public const string Publish = "movies:publish";
        public static readonly string[] All = [Read, Create, Update, Delete, Publish];
    }

    public static class Payments
    {
        public const string Read = "payments:read";
        public const string Process = "payments:process";
        public const string Refund = "payments:refund";
        public static readonly string[] All = [Read, Process, Refund];
    }

    public static readonly string[] All = [.. Bookings.All, .. Movies.All, .. Payments.All];

    /// <summary>
    /// Матриця ролей (таблиця 7). Keycloak видає ці permissions у токені (Permission Policies, описані в infra/keycloak);
    /// для токенів Auth Service (ролі Admin / User у JWT) мікросервіс застосовує ту саму матрицю сам.
    /// payments — ЛИШЕ admin: свідоме рішення, платежі — найчутливіший ресурс.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string[]> RoleMatrix = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["admin"] = All,
        ["manager"] = [Bookings.Read, Bookings.Update, Bookings.Approve, Movies.Read, Movies.Update, Movies.Publish],
        ["user"] = [Bookings.Read, Bookings.Create, Movies.Read],
        ["guest"] = [Movies.Read]
    };

    /// <summary>
    /// Scope IdentityServer (OAuth 2.0), що покриває permission: читання — «.read», будь-яка зміна — «.write».
    /// Наприклад, bookings:approve ← bookings.write. Так scope-based токени IdentityServer проходять ту саму перевірку на ендпоінті.
    /// </summary>
    public static string OAuthScopeFor(string permission)
    {
        var (resource, action) = (permission[..permission.IndexOf(':')], permission[(permission.IndexOf(':') + 1)..]);
        return action == "read" ? $"{resource}.read" : $"{resource}.write";
    }
}

/// <summary>Scopes IdentityServer (Частина 2) — однакові в Platform.IdentityServer/Config.cs і в політиках сервісів.</summary>
public static class OAuthScopes
{
    public const string BookingsRead = "bookings.read";
    public const string BookingsWrite = "bookings.write";
    public const string MoviesRead = "movies.read";
    public const string MoviesWrite = "movies.write";
    public const string ReviewsRead = "reviews.read";
    public const string ReviewsWrite = "reviews.write";
    public const string PaymentsRead = "payments.read";
    public const string PaymentsWrite = "payments.write";
}
