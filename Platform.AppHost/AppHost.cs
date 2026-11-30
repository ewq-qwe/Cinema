// Оркестрація .NET Aspire (Лаб. 05–08): одна команда піднімає всю платформу —
// контейнери SQL Server, MongoDB, Redis і RabbitMQ з постійними томами, три мікросервіси (Лаб. 02–04), Aggregator і API Gateway.
// AppHost не містить бізнес-логіки: лише ресурси, зв'язки (WithReference) і порядок запуску (WaitFor).
//   dotnet run --project Platform.AppHost
var builder = DistributedApplication.CreateBuilder(args);

// ---------- Бази даних ----------
// Пароль SQL Server — параметр-секрет: user-secrets AppHost (Parameters:sql-password) або ввести в Dashboard.
// Том зберігає і дані, і пароль sa, тому пароль має бути тим самим між запусками.
var sqlPassword = builder.AddParameter("sql-password", secret: true);
var sql = builder.AddSqlServer("sql", sqlPassword)
                 .WithDataVolume("cinema-sql-data");

// CinemaBooking (Лаб. 02) — схема, процедури й дані зі скриптів Лаб. 01 (db/p1).
// schema.sql створює БД з нуля, тому з томом виконуємо скрипти лише при першому створенні:
// якщо БД уже існує, SET NOEXEC ON лише компілює решту батчів, нічого не змінюючи.
var scriptsDir = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", "db", "p1"));
var creationScript = string.Join(Environment.NewLine,
[
    "IF DB_ID(N'CinemaBooking') IS NOT NULL SET NOEXEC ON;",
    "GO",
    .. new[] { "schema.sql", "procedures.sql", "seed.sql", "security.sql" }
        .Select(file => File.ReadAllText(Path.Combine(scriptsDir, file))),
    "GO",
    "SET NOEXEC OFF;",
    "GO"
]);
// Імена ресурсів БД = імена рядків підключення, які сервіси вже читають (ConnectionStrings:BookingDb тощо)
var bookingDb = sql.AddDatabase("BookingDb", databaseName: "CinemaBooking").WithCreationScript(creationScript);
var catalogDb = sql.AddDatabase("CatalogDb", databaseName: "CinemaCatalog");   // схему створюють міграції EF Core

var mongo = builder.AddMongoDB("mongo")
                   .WithDataVolume("cinema-mongo-data");
var reviewsDb = mongo.AddDatabase("ReviewsDb", databaseName: "cinema_reviews");  // індекси й сідінг — на старті сервісу

// ---------- Лаб. 06: Redis — L2-кеш (спільний для реплік) і кеш агрегованих відповідей ----------
// Сервіси отримують ConnectionStrings:redis через WithReference.
var redis = builder.AddRedis("redis")
                   .WithDataVolume("cinema-redis-data");

// ---------- Лаб. 08: брокер повідомлень RabbitMQ — асинхронні integration events між сервісами ----------
// Ім'я ресурсу "messaging" = ім'я рядка підключення, яке читає AddRabbitMQClient("messaging") у сервісах.
// WithDataVolume — durable-черги й persistent-повідомлення переживають перезапуск контейнера;
// WithManagementPlugin — веб-інтерфейс керування на фіксованому порту 15672 (exchanges, черги, bindings, DLQ).
// Облікові дані генерує Aspire (параметри messaging-username / messaging-password, зберігаються в user-secrets AppHost).
var rabbit = builder.AddRabbitMQ("messaging")
                    .WithDataVolume("cinema-rabbitmq-data")
                    .WithManagementPlugin(port: 15672);

// ======================================= Лаб. 09: аутентифікація та авторизація =======================================
// Секрети — параметри AppHost: Aspire генерує їх при першому запуску й зберігає в user-secrets (persist), у репозиторії їх немає.
var jwtSecret = builder.AddParameter("jwt-secret", new GenerateParameterDefault { MinLength = 48, Special = false }, secret: true, persist: true);
var aggregatorSecret = builder.AddParameter("aggregator-client-secret", new GenerateParameterDefault { MinLength = 32, Special = false }, secret: true, persist: true);
// Пароль тестових користувачів (admin Auth Service, alice / bob IdentityServer) — лише для розробки
var seedPassword = builder.AddParameter("seed-user-password", new GenerateParameterDefault { MinLength = 16, MinUpper = 1, MinLower = 1, MinNumeric = 1, Special = false }, secret: true, persist: true);

// ---------- Частина 1: Auth Service — ASP.NET Identity в ОКРЕМІЙ базі IdentityDb ----------
var identityDb = sql.AddDatabase("IdentityDb");   // схему створюють EF-міграції Auth Service

// ---------- Частина 2: Duende IdentityServer — ОКРЕМИЙ SQL Server (ізоляція безпеки від бізнес-БД) ----------
var identityServerDb = builder.AddSqlServer("identityserver-sql", sqlPassword)
                              .WithDataVolume("cinema-identityserver-sql-data")
                              .AddDatabase("IdentityServerDb");
var identityServer = builder.AddProject<Projects.Platform_IdentityServer>("identityserver")   // http://localhost:5010 (launchSettings / Kestrel)
                            .WithReference(identityServerDb).WaitFor(identityServerDb)
                            .WithEnvironment("Clients__Aggregator__Secret", aggregatorSecret)
                            .WithEnvironment("Seed__UserPassword", seedPassword)
                            .WithHttpHealthCheck("/health/ready", endpointName: "http");

// ---------- Частина 3: Keycloak (траєкторія Б — Aspire-інтеграція) ----------
// Контейнер Keycloak на фіксованому порту 8080, WithDataVolume — realm, clients і користувачі (створені `pulumi up`) переживають перезапуск.
// Адміністратор admin / параметр keycloak-password (генерує Aspire); realm описує Pulumi-проєкт infra/keycloak.
var keycloak = builder.AddKeycloak("keycloak", 8080)
                      .WithDataVolume("cinema-keycloak-data");
// Лаб. 10: у publish-режимі (маніфест для Aspir8 / Kubernetes) Aspire запускає Keycloak командою `start` (production),
// яка без сертифіката TLS не стартує. TLS у локальному кластері не налаштований — дозволяємо HTTP всередині кластера.
if (builder.ExecutionContext.IsPublishMode)
    keycloak.WithEnvironment("KC_HTTP_ENABLED", "true")
            .WithEnvironment("KC_HOSTNAME_STRICT", "false");

// WaitFor(sql), а не WaitFor(identityDb): базу (якщо її ще немає) створюють EF-міграції Auth Service під час старту —
// на томі, створеному в попередніх лабах, Aspire не завжди встигає створити нову базу, і health check IdentityDb блокував би старт
var authService = builder.AddProject<Projects.Auth_Api>("auth-api")
                         .WithReference(identityDb).WaitFor(sql)
                         .WithEnvironment("Authentication__AuthService__SecretKey", jwtSecret)
                         .WithEnvironment("Seed__AdminEmail", "admin@cinema.local")
                         .WithEnvironment("Seed__AdminPassword", seedPassword)
                         .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                         .WithHttpHealthCheck("/health/ready", endpointName: "http");

// Однакові налаштування валідації JWT для всіх споживачів токенів: секрет Auth Service, Authority IdentityServer, Keycloak (service discovery)
IResourceBuilder<ProjectResource> WithPlatformAuth(IResourceBuilder<ProjectResource> project) => project
    .WithEnvironment("Authentication__AuthService__SecretKey", jwtSecret)
    .WithEnvironment("Authentication__IdentityServer__Authority", identityServer.GetEndpoint("http"))
    .WithEnvironment("Authentication__Keycloak__Realm", "CinemaRealm")
    .WithReference(keycloak);

// ---------- Мікросервіси (Лаб. 02–04). Ім'я ресурсу = логічне ім'я для service discovery ----------
// Лаб. 06: кожен сервіс має два endpoint-и в Kestrel:Endpoints свого appsettings.json — "http" (REST через Gateway)
// і "grpc" з Protocols=Http2 (h2c без TLS для внутрішніх gRPC-викликів). Aspire бере їх з конфігурації сервісу
// й лише підставляє адреси; агрегатор звертається до http://_grpc.<сервіс>.
var booking = WithPlatformAuth(builder.AddProject<Projects.Booking_Api>("booking-api"))   // Лаб. 09: JWT трьох IdP
                     .WithReference(bookingDb)
                     .WaitFor(bookingDb)
                     .WithReference(rabbit).WaitFor(rabbit)            // Лаб. 08: споживає події Каталогу (копія Movies)
                     .WaitFor(keycloak)                                // Лаб. 09: Resource Server booking-api
                     .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                     .WithHttpHealthCheck("/health/ready", endpointName: "http");   // Лаб. 07: стан у Dashboard; WaitFor чекає Healthy

var catalog = WithPlatformAuth(builder.AddProject<Projects.Catalog_Api>("catalog-api"))
                     .WithReference(catalogDb).WaitFor(catalogDb)
                     .WithReference(redis).WaitFor(redis)
                     .WithReference(rabbit).WaitFor(rabbit)            // Лаб. 08: публікує події про фільми (catalog-events)
                     .WaitFor(keycloak)                                // Лаб. 09: Resource Server catalog-api
                     .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                     .WithHttpHealthCheck("/health/ready", endpointName: "http");   // Лаб. 07: стан у Dashboard; WaitFor чекає Healthy

var reviews = WithPlatformAuth(builder.AddProject<Projects.Reviews_WebApi>("reviews-api"))
                     .WithReference(reviewsDb).WaitFor(reviewsDb)
                     .WithReference(redis).WaitFor(redis)
                     .WithReference(rabbit).WaitFor(rabbit)            // Лаб. 08: споживає події Каталогу (movieTitle у відгуках)
                     .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                     .WithHttpHealthCheck("/health/ready", endpointName: "http");   // Лаб. 07: стан у Dashboard; WaitFor чекає Healthy

// ---------- Лаб. 09: демо-сервіс платежів (permission-based авторизація, доступ лише admin) ----------
var payments = WithPlatformAuth(builder.AddProject<Projects.Payments_Api>("payments-api"))
                      .WaitFor(keycloak)                               // Resource Server payments-api
                      .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                      .WithHttpHealthCheck("/health/ready", endpointName: "http");

// ---------- Aggregator: gRPC-клієнт трьох сервісів + кеш агрегатів у Redis; стартує після них ----------
// Лаб. 09: до сервісів ходить з токеном Client Credentials від IdentityServer (клієнт aggregator_service)
var aggregator = WithPlatformAuth(builder.AddProject<Projects.Platform_Aggregator>("aggregator"))
                        .WithReference(booking).WithReference(catalog).WithReference(reviews)
                        .WithReference(redis).WaitFor(redis)
                        .WithEnvironment("Authentication__IdentityServer__ClientId", "aggregator_service")
                        .WithEnvironment("Authentication__IdentityServer__ClientSecret", aggregatorSecret)
                        .WaitFor(identityServer)
                        .WaitFor(booking).WaitFor(catalog).WaitFor(reviews)
                        .WithUrlForEndpoint("http", url => url.Url = "/swagger")
                     .WithHttpHealthCheck("/health/ready", endpointName: "http");   // Лаб. 07: стан у Dashboard; WaitFor чекає Healthy

// Лаб. 07: WithHttpHealthCheck("/health/ready") — Dashboard показує Healthy / Degraded / Unhealthy кожного ресурсу,
// а WaitFor тепер чекає, поки залежність стане ЗДОРОВОЮ (БД, Redis, gRPC-залежності), а не лише запуститься.
// Endpoint "http" вказано явно: поруч є HTTP/2-only "grpc", на який HTTP/1.1-перевірка потрапляти не повинна.

// ---------- API Gateway: єдина точка входу на фіксованому порту 5000 ----------
// Порядок запуску: БД → сервіси → Aggregator → Gateway
// Лаб. 09: маршрути /auth/** і /users/** → auth-api, /api/payments → payments-api; JWT валідується в Gateway до проксіювання
WithPlatformAuth(builder.AddProject<Projects.Platform_ApiGateway>("gateway"))
       .WithHttpEndpoint(port: 5000, name: "public")
       .WithReference(booking).WithReference(catalog).WithReference(reviews)
       .WithReference(aggregator)
       .WithReference(authService).WithReference(payments)
       .WaitFor(aggregator).WaitFor(authService).WaitFor(payments)
       .WithHttpHealthCheck("/health/ready", endpointName: "http");

builder.Build().Run();
