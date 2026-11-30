namespace CinemaKeycloak;

/// <summary>Resource Server (мікросервіс) і повний набір його scopes (таблиця 6; orders → bookings, products → movies).</summary>
public sealed record ResourceServerSpec(string ClientId, string Resource, string[] Scopes, string Description);

/// <summary>
/// Матриця «роль → scopes на кожному Resource Server» (таблиця 7). З неї будуються Permission Policies:
/// на кожен scope — permission, у якому перелічено ролі, яким цей scope дозволено.
/// payments-api свідомо дає permissions ЛИШЕ admin.
/// </summary>
public static class AccessMatrix
{
    public static readonly ResourceServerSpec[] ResourceServers =
    [
        new("booking-api", "bookings", ["bookings:read", "bookings:create", "bookings:update", "bookings:delete", "bookings:approve"],
            "Бронювання квитків (orders-api з методички)"),
        new("catalog-api", "movies", ["movies:read", "movies:create", "movies:update", "movies:delete", "movies:publish"],
            "Каталог фільмів (products-api з методички)"),
        new("payments-api", "payments", ["payments:read", "payments:process", "payments:refund"],
            "Платежі — найчутливіший ресурс, лише admin")
    ];

    public static readonly string[] Roles = ["admin", "manager", "user", "guest"];

    public static readonly Dictionary<string, string[]> RoleScopes = new()
    {
        ["admin"] = ResourceServers.SelectMany(r => r.Scopes).ToArray(),
        ["manager"] = ["bookings:read", "bookings:update", "bookings:approve", "movies:read", "movies:update", "movies:publish"],
        ["user"] = ["bookings:read", "bookings:create", "movies:read"],
        ["guest"] = ["movies:read"]
    };

    /// <summary>Тестові користувачі: по одному на кожну роль.</summary>
    public static readonly (string Username, string FirstName, string LastName, string Role)[] Users =
    [
        ("alice.admin", "Аліса", "Коваль", "admin"),
        ("john.manager", "Іван", "Менеджер", "manager"),
        ("bob.user", "Богдан", "Глядач", "user"),
        ("gina.guest", "Галина", "Гостя", "guest")
    ];
}
