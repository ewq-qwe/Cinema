# Кінотеатр «Кадр» — мікросервісна платформа на .NET

* **Лаб. 01** — три бази даних для мікросервісів (розділи нижче, від «Що де лежить»).
* **Лаб. 02** — мікросервіс «Бронювання» як вертикаль DAL → BLL → API на ADO.NET + Dapper із запуском через .NET Aspire: розділ «Лаб. 02».
* **Лаб. 03** — мікросервіс «Каталог» на EF Core: Code-First, Fluent API, міграції, Repository / Unit of Work, специфікації, FluentValidation, Serilog: розділ «Лаб. 03».
* **Лаб. 04** — мікросервіс «Відгуки» на MongoDB за Clean Architecture: CQRS + MediatR, Value Objects, Pipeline Behaviors, BsonClassMap, індекси й сідінг: розділ «Лаб. 04».
* **Лаб. 05** — усі три сервіси в одній платформі .NET Aspire: ServiceDefaults (Serilog + OpenTelemetry + CorrelationId), API Gateway на YARP, Aggregator: розділ «Лаб. 05».
* **Лаб. 06** — gRPC між Aggregator і сервісами, дворівневий кеш (IMemoryCache + Redis), кеш агрегованих відповідей, метрики кешу: розділ «Лаб. 06».
* **Лаб. 07** — resilience-політики Polly за критичністю сервісів, retry gRPC-каналу, бізнес-метрики, liveness / readiness health checks (SQL Server, MongoDB, Redis, gRPC Health Protocol): розділ «Лаб. 07».
* **Лаб. 08** — подієва архітектура на RabbitMQ: Каталог публікує integration events через transactional outbox, Бронювання й Відгуки оновлюють копії даних (політика дублювання з Лаб. 01); ідемпотентні споживачі, повтори, DLQ, трасування через брокер: розділ «Лаб. 08».
* **Лаб. 09** — аутентифікація та авторизація трьома способами: власний Auth Service (ASP.NET Identity + JWT, refresh rotation), Duende IdentityServer (Authorization Code + PKCE, Client Credentials), Keycloak з realm як кодом (Pulumi) і permission-based авторизацією [RequirePermission] на кожному ендпоінті: розділ «Лаб. 09».
* **Лаб. 10** — розгортання в Kubernetes (Docker Desktop) двома способами: уся платформа через Aspir8 (`aspirate generate / apply`, `Platform.AppHost/aspirate-output`) і вручну — багатоетапні Dockerfile та власні маніфести Deployment / Service для gateway, catalog-api, auth-api (`deploy/k8s`), проби з Лаб. 07, ConfigMap і Secret, service discovery через DNS Kubernetes: розділ «Лаб. 10» в кінці файлу.

**Домен.** Кінотеатр «Кадр» (вигаданий, 2 зали) продає квитки онлайн. Глядачі дивляться афішу, бронюють і оплачують місця на сеанс, а після перегляду пишуть відгуки й обговорюють фільми. Адміністратор веде каталог фільмів і розклад.

| № | Контекст (мікросервіс) | БД | Технологія | Сутності / колекції |
|---|---|---|---|---|
| 1 | **Бронювання квитків** | `CinemaBooking` | SQL Server + процедури (ADO.NET & Dapper — Лаб. 02) | Customers, Movies (копія), Halls, Seats, Sessions, Bookings, BookingPayments, Tickets |
| 2 | **Каталог фільмів** | `CinemaCatalog` | SQL Server + EF Core Code First | Genres, Movies, MovieDetails, People, MovieCredits |
| 3 | **Відгуки та обговорення** | `cinema_reviews` | MongoDB | reviews, discussions, messages, movieRatings |

Між базами немає жодного FOREIGN KEY: посилання на чужу сутність — звичайне поле з її Id. Детально: [docs/01-domain-and-contexts.md](docs/01-domain-and-contexts.md).

## Що де лежить

```
README.md                  опис домену, розгортання, таблиця дублювання
docs/                      опис контекстів, ERD (Mermaid + .dbml), приклади документів MongoDB (samples/*.json)
db/
├── p1/                    Проєкт №1 — CinemaBooking (SQL Server)
│   ├── schema.sql         БД, таблиці, ключі, обмеження, індекси, представлення
│   ├── procedures.sql     6 збережуваних процедур (CRUD + бізнес-операції)
│   ├── seed.sql           тестові дані (ідемпотентно)
│   ├── security.sql       логін застосунку booking_app, найменші привілеї
│   ├── queries.sql        запити: пагінація, пошук, розклад, схема залу
│   └── verify.sql         перевірки: CRUD, обмеження, переходи статусів, FK, права
├── p2/                    Проєкт №2 — CinemaCatalog (SQL Server, схема EF Core)
│   ├── schema.sql         БД, 5 сутностей, ключі, обмеження, індекси
│   ├── seed.sql           довідникові дані (ідемпотентно)
│   └── security.sql       логін застосунку catalog_app
└── p3/                    Проєкт №3 — cinema_reviews (MongoDB)
    ├── collections.js     колекції з JSON Schema Validation + індекси
    ├── seed.js            тестові документи (ідемпотентно, upsert)
    └── queries.js         запити й агрегації
scripts/deploy.ps1         розгортання всіх трьох БД однією командою
Platform.slnx              одне рішення на всю платформу
Platform.AppHost/          оркестрація .NET Aspire (AppHost.cs): SQL Server, MongoDB, Redis і RabbitMQ з томами, сервіси, Aggregator, Gateway
                           Лаб. 10: aspirate.json, manifest.json, aspirate-output/ (kustomize-маніфести Aspir8, без секретів),
                           aspirate-manifest.ps1 і aspirate-sanitize.ps1 (підготовка маніфесту й винесення паролів у Secret)
deploy/k8s/                Лаб. 10: власні маніфести — Deployment + Service для gateway, catalog-api, auth-api, інфраструктура, ConfigMap (README.md — Secrets і демонстрації)
Platform.ServiceDefaults/  спільні налаштування (Лаб. 05): Serilog, OpenTelemetry, CorrelationId, health checks, service discovery
Platform.EventBus/         шина подій (Лаб. 08): RabbitMQ — підключення, топологія, publisher, базовий consumer, контракти подій (+ Platform.EventBus.Tests)
Platform.IdentityServer/   Duende IdentityServer (Лаб. 09): Config.cs (clients, scopes, resources), Quickstart UI, міграції трьох контекстів
Platform.ApiGateway/       API Gateway на YARP — єдина точка входу (http://localhost:5000); Лаб. 09: валідація JWT до проксіювання, X-User-Id; Лаб. 10: Dockerfile
Platform.Aggregator/       Aggregator Pattern: gRPC-клієнти трьох сервісів, кеш агрегатів у Redis, Resilience/ (Polly), HealthChecks/, Metrics/ (+ Platform.Aggregator.Tests)
Services/Booking/          мікросервіс «Бронювання» (Проєкт №1, Лаб. 02): Booking.Api (+ Protos/, Grpc/, Metrics/, HealthChecks/, IntegrationEvents/) · Booking.Bll · Booking.Dal (+ Migrations/) · Booking.Domain · Booking.Tests
Services/Catalog/          мікросервіс «Каталог» (Проєкт №2, Лаб. 03): Catalog.Api (+ Dockerfile, Protos/, Grpc/, Metrics/, HealthChecks/, IntegrationEvents/) · Catalog.Bll (+ Caching/, IntegrationEvents/) · Catalog.Dal (+ IntegrationEventLog/) · Catalog.Domain · Catalog.Tests
Services/Auth/             Auth Service (Лаб. 09): Auth.Api (ASP.NET Identity + JWT, Migrations/, Лаб. 10: Dockerfile) · Auth.Tests
Services/Payments/         демо-сервіс платежів (Лаб. 09): Payments.Api — permission-based авторизація, доступ лише admin
Services/Reviews/          мікросервіс «Відгуки» (Проєкт №3, Лаб. 04): Reviews.Domain · Reviews.Application (+ Common/Caching/) · Reviews.Infrastructure · Reviews.WebApi (+ Protos/, Grpc/, Metrics/, HealthChecks/, IntegrationEvents/) · Reviews.Tests
infra/keycloak/            Pulumi-проєкт (Лаб. 09): realm CinemaRealm, resource servers зі scopes, ролі, clients, тестові користувачі
```

| Артефакт | Файл |
|---|---|
| Опис домену, контексти, агрегати, вибір ключів | [docs/01-domain-and-contexts.md](docs/01-domain-and-contexts.md) |
| Проєкт №1: ERD, зв'язки, індекси, процедури | [docs/02-booking-db.md](docs/02-booking-db.md), [docs/erd/booking.dbml](docs/erd/booking.dbml) |
| Проєкт №2: ERD, Fluent API, seed, міграції | [docs/03-catalog-db.md](docs/03-catalog-db.md), [docs/erd/catalog.dbml](docs/erd/catalog.dbml) |
| Проєкт №3: колекції, моделювання, приклади документів, запити | [docs/04-reviews-db.md](docs/04-reviews-db.md), [docs/samples](docs/samples) |

ERD у форматі dbdiagram.io: відкрийте https://dbdiagram.io/d і вставте вміст `.dbml`-файлу.

## Політика дублювання даних

| Поле | Де зберігається | Джерело (власник) | Політика узгодженості |
|---|---|---|---|
| `Movies.Title`, `DurationMinutes`, `AgeRating` | CinemaBooking (локальна копія довідника) | `Movies` у CinemaCatalog | **копія**, оновлюється подіями з Каталогу (механізм — Лаб. 08) |
| `Bookings.MovieTitle`, `Bookings.SessionStartsAt` | CinemaBooking | `Movies` (копія) / `Sessions` | **знімок** на момент бронювання — не оновлюється (це те, що надруковано на квитку) |
| `Tickets.Price` | CinemaBooking | `Sessions.BasePrice` × тип місця | **знімок** ціни на момент бронювання — не оновлюється |
| `reviews.movieTitle`, `discussions.movieTitle`, `movieRatings.movieTitle` | cinema_reviews | `Movies` у CinemaCatalog | **копія**, оновлюється подіями з Каталогу (запит 9 у `db/p3/queries.js` показує оновлення) |
| `reviews.author.customerId`, `messages.author.customerId` | cinema_reviews | `Customers.Id` у CinemaBooking | лише **ідентифікатор**, без FK |
| `reviews.author.displayName`, `comments[].author` | cinema_reviews | `Customers.FullName` у CinemaBooking | **знімок** підпису на момент публікації — не оновлюється |
| `movieRatings.average`, `count`, `distribution` | cinema_reviews | `reviews` (та сама БД) | **проєкція**, перераховується агрегацією `$merge` |

Немає даних, які незалежно редагуються в двох сервісах (dual write). Змінити назву фільму може лише Каталог.

## Розгортання з нуля

Потрібно: **Docker Desktop** (з WSL 2) і **.NET SDK 10**.

**Автоматично (усі три БД однією командою):**

```bash
powershell -ExecutionPolicy Bypass -File scripts\deploy.ps1
```

Скрипт виконує кроки нижче і **запускає seed удруге**, щоб показати, що дублікати не з'являються.

**Вручну, по кроках** (порядок важливий):

1. Запустити контейнери: SQL Server 2022 на `1433`, MongoDB 7 на `27017`. Папка `db/` монтується в контейнери як `/scripts`.
   ```bash
   docker compose up -d --wait
   ```
2. **Проєкт №1:** `p1/schema.sql` → `p1/procedures.sql` → `p1/seed.sql` → `p1/security.sql`. Для кожного файлу (змініть шлях):
   ```bash
   docker exec cinema-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "Cinema_Dev_2026!" -C -I -b -W -f 65001 -i /scripts/p1/schema.sql
   ```
3. **Проєкт №2:** `p2/schema.sql` → `p2/seed.sql` → `p2/security.sql` (та сама команда `sqlcmd`).
   Це проєкт схеми з Лаб. 01. Робоча БД мікросервісу «Каталог» (Лаб. 03) створюється міграціями EF Core — див. розділ «Лаб. 03».
4. **Проєкт №3:** `p3/collections.js` → `p3/seed.js`:
   ```bash
   docker exec cinema-mongo mongosh --quiet /scripts/p3/collections.js
   ```

`schema.sql` обох SQL-проєктів створює БД з нуля, тому розгортання можна повторювати. `seed.*` можна запускати скільки завгодно разів: дублікатів не буде.

## Облікові записи

| Що | Логін | Пароль | Доступ |
|---|---|---|---|
| SQL Server, адміністратор | `sa` | `Cinema_Dev_2026!` | усе |
| Застосунок Бронювання | `booking_app` | `Kadr_Tickets#2026` | лише CinemaBooking: процедури, CRUD глядачів без DELETE |
| Застосунок Каталогу | `catalog_app` | `Kadr_Films#2026` | лише CinemaCatalog: читання/запис даних, без зміни схеми |
| MongoDB | — | — | без автентифікації (локальна розробка) |

Паролі навчальні. У реальному проєкті вони зберігаються в секретах, а не в репозиторії.

**SSMS:** сервер `localhost,1433`, «Проверка подлинности SQL Server», `sa` / пароль, ✅ «Доверенный сертификат сервера».
**MongoDB Compass:** `mongodb://localhost:27017`. Якщо на ПК встановлено ще й локальний MongoDB (служба `MongoDB`), він перехоплює `localhost`. Тоді використовуйте `mongodb://[::1]:27017` або зупиніть службу.

## Перевірка

| Що | Команда |
|---|---|
| Проєкт №1: CRUD-процедури, обмеження, недопустимі переходи, конкурентність, FK, права | `docker exec cinema-sql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "Cinema_Dev_2026!" -C -I -W -f 65001 -i /scripts/p1/verify.sql` |
| Проєкт №1: пошук, пагінація, розклад, схема залу | та сама команда з `/scripts/p1/queries.sql` |
| Повторний seed без дублікатів | та сама команда з `/scripts/p1/seed.sql` або `/scripts/p2/seed.sql`: таблиця кількостей не змінюється; `mongosh … /scripts/p3/seed.js` → «додано 0» |
| Проєкт №2: міграції, сідінг і запити EF Core | див. розділ «Лаб. 03» |
| Проєкт №3: агрегації, embedding/reference, валідація | `docker exec cinema-mongo mongosh --quiet /scripts/p3/queries.js` |

**Самоперевірка з умови:**
* `SELECT * FROM sys.foreign_keys` у кожній SQL-базі — усі FK ведуть на таблиці тієї ж бази (розділ 7 у `db/p1/verify.sql`).
* «Використати» неоплачене бронювання → `50002 Недопустимий перехід статусу: Created -> Used` (розділ 5).
* `db.reviews.find()` повертає документи з різними наборами полів (`quick` / `full` / `critic`).
* Поля з таблиці дублювання не мають FK на іншу базу; знімки позначені коментарями в DDL.

Скинути все й почати з нуля:

```bash
docker compose down -v
```

---

## Лаб. 02 — мікросервіс Booking (ADO.NET + Dapper, Aspire)

Вертикаль від бази Проєкту №1 (`CinemaBooking`, скрипти `db/p1`) до REST API: **DAL → BLL → Web/API**, Unit of Work з транзакціями, DTO + AutoMapper, ProblemDetails, Swagger, запуск через .NET Aspire.

### Що потрібно

* **.NET SDK 10**, **Docker Desktop** (запущений; WSL 2).
* AutoMapper ≥ 15 має комерційну ліцензію з безкоштовною Community-редакцією: ключ з https://automapper.io вписується в `Services/Booking/Booking.Api/appsettings.json` → `AutoMapper:LicenseKey`. Без ключа все працює, лише в лог пишеться попередження.
* **Windows із Smart App Control = On** блокує непідписані DLL, зібрані локально (журнал `CodeIntegrity`, подія 3077, політика `VerifiedAndReputableDesktop`). Тоді API не стартує ні через Aspire, ні через `dotnet run`. Варіанти: вимкнути Smart App Control (Безпека Windows → Керування застосунками та браузером) або запускати API в контейнері (нижче).

### Запуск однією командою (Aspire)

```bash
dotnet run --project Platform.AppHost
```

Dashboard: http://localhost:15180 (посилання з токеном входу — у консолі). AppHost піднімає **SQL Server у контейнері** (ресурс `sql`), створює БД `CinemaBooking` зі скриптів `db/p1` (schema → procedures → seed → security) і запускає **`booking-api`** з рядком підключення `BookingDb`. Повне посилання на Dashboard з токеном з'являється в консолі (`Login URL: http://localhost:15180/login?t=…`). У Dashboard обидва ресурси мають статус **Running**, а в рядку `booking-api` є посилання на `/swagger`.

> Ім'я ресурсу бази `BookingDb` = ім'я рядка підключення в `appsettings.json`, тому Aspire передає його в API як `ConnectionStrings__BookingDb` без змін у коді API. БД у контейнері Aspire щоразу створюється заново, тож тестові сеанси завжди «завтра».

### Запуск без Aspire

```bash
docker compose up -d --wait
```

```bash
dotnet run --project Services/Booking/Booking.Api
```

Swagger: http://localhost:5093/swagger. API підключається до `localhost,1433` під логіном застосунку `booking_app` (найменші привілеї, `db/p1/security.sql`). Рядок підключення перевизначається змінною `ConnectionStrings__BookingDb`.

API в Linux-контейнері (обхід Smart App Control; БД — `cinema-sql` з docker compose; запускати з кореня репозиторію в cmd):

```bash
docker run --rm -it --network project_default -p 5095:8080 -v "%cd%:/src:ro" -e ASPNETCORE_ENVIRONMENT=Development -e ASPNETCORE_URLS=http://+:8080 -e "ConnectionStrings__BookingDb=Server=cinema-sql,1433;Database=CinemaBooking;User Id=booking_app;Password=Kadr_Tickets#2026;TrustServerCertificate=True" mcr.microsoft.com/dotnet/sdk:10.0 sh -c "mkdir /work && cd /src && tar --exclude=bin --exclude=obj -cf - Services Directory.Build.props global.json | tar -xf - -C /work && cd /work/Services/Booking/Booking.Api && dotnet run --no-launch-profile"
```

### Схема рішення

```mermaid
flowchart LR
    subgraph Api["Booking.Api"]
        C["Controllers<br/>Customers · Sessions · Bookings"]
        H["DomainExceptionHandler<br/>→ ProblemDetails"]
    end
    subgraph Bll["Booking.Bll"]
        S["CustomerService · SessionService · BookingService"]
        D["DTO + DataAnnotations"]
        M["Профілі AutoMapper"]
    end
    subgraph Dal["Booking.Dal"]
        U["UnitOfWork<br/>одне з'єднання + транзакція"]
        R1["CustomerRepository<br/>чистий ADO.NET"]
        R2["SessionRepository · BookingRepository · PaymentRepository<br/>Dapper : BaseDapperRepository"]
    end
    Dom["Booking.Domain<br/>моделі · винятки · константи"]
    DB[("CinemaBooking<br/>SQL Server")]
    C --> S --> U
    U --> R1 --> DB
    U --> R2 --> DB
    S -.-> Dom
    U -.-> Dom
```

| Проєкт | Вміст |
|---|---|
| `Booking.Domain` | моделі таблиць (`Customer`, `Session`, `Booking`, `Ticket`, `BookingPayment`…), доменні винятки `NotFoundException` / `BusinessConflictException` / `ValidationException`, константи статусів |
| `Booking.Dal` | `IGenericRepository<T>` і конкретні інтерфейси; `CustomerRepository` (**чистий ADO.NET**, свідомо без Generic Repository); `SessionRepository`, `BookingRepository`, `PaymentRepository` (**Dapper**, спільний CRUD у `BaseDapperRepository<T>`); `UnitOfWork`; `SqlErrorTranslator` (SqlException → доменні винятки) |
| `Booking.Bll` | сервіси, DTO з валідацією, профілі AutoMapper |
| `Booking.Api` | тонкі контролери з атрибутною маршрутизацією, `DomainExceptionHandler`, Serilog, Swagger |
| `Booking.Tests` | unit-тести BLL (NSubstitute) + `AssertConfigurationIsValid` для AutoMapper |

Залежності в один бік: **Api → Bll → Dal**; `Domain` бачать і Dal, і Bll. Контролери не мають SQL і бізнес-правил. Увесь SQL лежить лише в `Booking.Dal`, усі значення передаються параметрами.

### Ендпоінти

| Метод | Шлях | Що робить | Статуси |
|---|---|---|---|
| GET | `/api/customers?search=&page=&pageSize=` | пошук глядачів з пагінацією | 200 |
| GET | `/api/customers/{id}` | глядач | 200, 404 |
| POST | `/api/customers` | створити | 201 + Location, 400, 409 (дубль email) |
| PUT | `/api/customers/{id}` | оновити (потрібен `rowVersion` з GET) | 200, 400, 404, 409 (конфлікт версій) |
| DELETE | `/api/customers/{id}` | м'яке видалення | 204, 404, 409 (є активні бронювання) |
| GET | `/api/customers/{id}/bookings` | бронювання глядача | 200, 404 |
| GET | `/api/sessions?movieId=` | майбутні сеанси | 200 |
| GET | `/api/sessions/{id}` · `/api/sessions/{id}/seats` | сеанс · схема залу | 200, 404 |
| POST · PUT · DELETE | `/api/sessions` · `/api/sessions/{id}` | CRUD розкладу | 201/200/204, 400, 404, 409 |
| GET | `/api/bookings/{id}` | бронювання з квитками й оплатою | 200, 404 |
| POST | `/api/bookings` | **забронювати** (транзакція) | 201 + Location, 400, 404, 409 (місце зайняте, сеанс почався) |
| POST | `/api/bookings/{id}/pay` | **оплатити** (транзакція, 2 репозиторії, ідемпотентно) | 200, 400, 404, 409 |
| POST | `/api/bookings/{id}/cancel` | скасувати (процедура `usp_Booking_ChangeStatus`) | 204, 404, 409 |
| POST | `/api/bookings/{id}/check-in` | вхід у зал, Paid → Used (та сама процедура) | 204, 404, 409 |

### Транзакції, ізоляція, конкурентність

| Операція | Що змінюється в одній транзакції UoW | Захист від гонок |
|---|---|---|
| `BookingService.CreateAsync` | `Bookings` (знімок `MovieTitle`, `SessionStartsAt`, `TotalAmount`) + `Tickets` (знімок `Price`, VIP × 1.5) | `UPDLOCK, HOLDLOCK` на перевірці зайнятих місць + фільтрований UNIQUE `(SessionId, SeatId) WHERE IsCancelled = 0` |
| `BookingService.PayAsync` | репозиторій 1: `Bookings` (Created → Paid); репозиторій 2: `BookingPayments` | `UPDLOCK` на рядку бронювання (**песимістично**); `TransactionId` — ключ **ідемпотентності** (UNIQUE) |
| `CustomerService.UpdateAsync` | `Customers` | **оптимістично**: `WHERE RowVersion = @RowVersion` → 409 |

* **Рівень ізоляції — `ReadCommitted`.** Вищі рівні (`RepeatableRead`, `Serializable`) прибирають більше аномалій читання, але тримають ширші блокування, і під навантаженням зростає ризик взаємних блокувань (deadlock) та очікувань. Тому послаблений рівень поєднується з **точковими** блокуваннями лише там, де потрібна гарантія: місця сеансу, рядок бронювання при оплаті. Додатково страхують UNIQUE-індекси БД.
* **Таймаути:** `CommandTimeout = 30 с` для кожної команди (`RepositoryBase`) і `Command Timeout=30` у рядку підключення. Довге блокування краще обірвати помилкою, ніж тримати з'єднання з пулу.
* **Відкат:** будь-який виняток усередині операції викликає `RollbackAsync`. Якщо запит обірвано, `DisposeAsync` UoW закриває незафіксовану транзакцію.
* **Optimistic vs pessimistic.** Оплата одного бронювання двома запитами одночасно — реальний сценарій (подвійне натискання, повтор callback-у), тому тут блокування рядка. Редагування профілю глядача — рідкісний конфлікт, і для нього достатньо RowVersion.

### Ланцюжок помилок: процедура → DAL → BLL → HTTP

| Джерело | DAL (`SqlErrorTranslator`) | HTTP (`DomainExceptionHandler`) |
|---|---|---|
| `THROW 50001` у процедурі | `NotFoundException` | 404 |
| `THROW 50002…50007` (недопустимий перехід, сеанс почався, …) | `BusinessConflictException` | 409 |
| порушення UNIQUE (2601/2627), FK (547) | `BusinessConflictException` | 409 |
| бізнес-валідація в сервісі | `ValidationException` | 400 |
| DataAnnotations на DTO | — (відхиляється до сервісу) | 400 `ValidationProblemDetails` |
| будь-що інше | — | 500 без внутрішніх подробиць |

Усі помилки повертаються у форматі **ProblemDetails** (RFC 9457) з `traceId`. Serilog пише один рядок логу на запит із `RequestId`, без секретів.

### Приклади запитів

У PowerShell використовуйте `curl.exe` (не аліас `curl`). Тіло з кирилицею надсилайте через Swagger / Postman або з файлу в UTF-8.

Створити глядача (201 + `Location`; апостроф безпечний, бо значення передаються лише параметрами):

```bash
curl -i -X POST http://localhost:5093/api/customers -H "Content-Type: application/json" -d "{\"fullName\":\"Sean O'Brien\",\"email\":\"obrien@example.com\"}"
```

Забронювати два місця на сеанс 2 (201):

```bash
curl -i -X POST http://localhost:5093/api/bookings -H "Content-Type: application/json" -d "{\"customerId\":2,\"sessionId\":2,\"seatIds\":[25,26]}"
```

**Відкат транзакції.** Оплата нового бронювання з `TransactionId`, що вже належить бронюванню №1, дає 409. Статус лишається `Created`, оплата не створюється:

```bash
curl -i -X POST http://localhost:5093/api/bookings/5/pay -H "Content-Type: application/json" -d "{\"amount\":360,\"method\":\"card\",\"transactionId\":\"SEED-TXN-0001\"}"
```

```bash
curl http://localhost:5093/api/bookings/5
```

Коректна оплата (200; повтор із тим самим `transactionId` не оплачує вдруге):

```bash
curl -X POST http://localhost:5093/api/bookings/5/pay -H "Content-Type: application/json" -d "{\"amount\":360,\"method\":\"card\",\"transactionId\":\"TXN-0005\"}"
```

Вхід у зал: перший раз 204, повторно **409** ProblemDetails (`Used -> Used`):

```bash
curl -i -X POST http://localhost:5093/api/bookings/5/check-in
```

Неіснуючий Id повертає **404**, а не 500:

```bash
curl -i http://localhost:5093/api/customers/999
```

### Тести

```bash
dotnet test --project Services/Booking/Booking.Tests
```

15 тестів:
- конфігурація AutoMapper;
- валідація DTO не залежить від культури ОС (uk-UA / en-US);
- «оплата неіснуючого → NotFound»;
- «помилка в другому репозиторії → Rollback без Commit»;
- ідемпотентність оплати;
- знімок назви й цін при бронюванні;
- зайняте місце / сеанс почався → Conflict;
- конфлікт RowVersion;
- видалення глядача з активними бронюваннями.

### Самоперевірка з умови

| Перевірка | Як | Результат |
|---|---|---|
| значення зі спецсимволом | POST глядача `Sean O'Brien` | 201, жодної SQL-помилки |
| помилка в другому репозиторії відкочує перший | оплата з чужим `TransactionId` | 409, статус лишився `Created` |
| повторний перехід статусу → 409 | `check-in` двічі | 409 ProblemDetails |
| неіснуючий Id → 404 | `GET /api/customers/999` | 404 ProblemDetails |
| AppHost: API і база Running | `dotnet run --project Platform.AppHost` | Dashboard |
| кожен ендпоінт у `/swagger` | Swagger UI | статуси з таблиці вище |

### Знімки екрана

Aspire Dashboard — `sql`, `BookingDb`, `booking-api` у статусі Running:

![Aspire Dashboard](docs/screenshots/lab02-aspire-dashboard.jpg)

Swagger — перелік ендпоінтів:

![Swagger](docs/screenshots/lab02-swagger.jpg)

---

## Лаб. 03 — мікросервіс Catalog (EF Core, Code-First)

Мікросервіс «Каталог фільмів» (Проєкт №2 з Лаб. 01) із тією самою будовою, що й Booking, але доступ до даних — на **EF Core**:
- моделі й Fluent API, міграції, LINQ to Entities;
- Async Generic Repository + 3 специфічні репозиторії + Unit of Work;
- специфікації (Ardalis.Specification);
- DTO + AutoMapper, DataAnnotations + FluentValidation;
- ProblemDetails, Serilog.

### Що потрібно

**.NET SDK 10** і **Docker Desktop**. Інструмент `dotnet-ef` прописано в локальному маніфесті (`dotnet-tools.json`), достатньо виконати:

```bash
dotnet tool restore
```

### Запуск

**Через Aspire (рекомендовано)** — SQL Server, обидві БД, Booking.Api і Catalog.Api однією командою:

```bash
dotnet run --project Platform.AppHost
```

`catalog-api` на старті сам застосовує міграції (`MigrateAsync`) до порожньої БД `CinemaCatalog` і запускає ідемпотентний сідінг. Swagger: http://localhost:5024/swagger. Dashboard: http://localhost:15180.

**Окремо, проти SQL Server з docker compose:**

```bash
docker compose up -d --wait sqlserver
```

```bash
dotnet run --project Services/Catalog/Catalog.Api
```

Рядок підключення `CatalogDb` (`appsettings.json`) веде на окрему БД `CinemaCatalogEf`. Її створюють міграції, а `CinemaCatalog` з docker compose — це SQL-проєкт схеми з Лаб. 01. Перевизначення: `ConnectionStrings__CatalogDb`.

**Docker-образ:**

```bash
docker build -f Services/Catalog/Catalog.Api/Dockerfile -t cinema-catalog-api .
```

### Міграції

Міграції лежать у [`Services/Catalog/Catalog.Dal/Migrations`](Services/Catalog/Catalog.Dal/Migrations): `InitialCreate` + знімок моделі. SQL-скрипт — [`Migrations/Scripts/InitialCreate.sql`](Services/Catalog/Catalog.Dal/Migrations/Scripts/InitialCreate.sql). DbContext — у `Catalog.Dal`, рядок підключення — у `Catalog.Api`, тому вказуються обидва проєкти.

```bash
dotnet ef migrations add <НазваЗміни> --project Services/Catalog/Catalog.Dal --startup-project Services/Catalog/Catalog.Api -o Migrations
```

```bash
dotnet ef database update --project Services/Catalog/Catalog.Dal --startup-project Services/Catalog/Catalog.Api
```

```bash
dotnet ef migrations script --idempotent --project Services/Catalog/Catalog.Dal --startup-project Services/Catalog/Catalog.Api -o Services/Catalog/Catalog.Dal/Migrations/Scripts/InitialCreate.sql
```

### Будова

| Проєкт | Вміст |
|---|---|
| `Catalog.Domain` | сутності `Genre`, `Movie`, `MovieDetail` (1:1), `Person`, `MovieCredit` (M:N з полями `Role`, `CharacterName`, `BillingOrder`, `CreditedAt`). Приватні setter-и, валідація в конструкторах, зміни лише методами (`ChangeDuration`, `SetDetail`, `AddCredit`, `RemoveCredit`, `Archive`). Винятки `DomainException`, `EntityNotFoundException`, `ConflictException`, `ValidationException` |
| `Catalog.Dal` | `CatalogDbContext` (`ApplyConfigurationsFromAssembly`), `Configurations/` (окремий `IEntityTypeConfiguration<T>` на кожну сутність: таблиці, ключі, довжини, `decimal(18,2)`, UNIQUE, CHECK, зв'язки, `HasData` жанрів), `Migrations/`, `GenericRepository<T>`, 3 специфічні репозиторії, `UnitOfWork`, `Seeding/DbInitializer` |
| `Catalog.Bll` | сервіси (`MovieService`, `GenreService`, `PersonService`), DTO, `Specifications/` (`MoviesFilterSpec`, `PeopleFilterSpec`), `Validators/` (FluentValidation), профілі AutoMapper |
| `Catalog.Api` | тонкі контролери, явний виклик валідаторів, `ExceptionToProblemDetailsHandler`, `CorrelationIdMiddleware`, Serilog, Swagger, Dockerfile |
| `Catalog.Tests` | 24 тести: правила сутностей, специфікації в пам'яті, репозиторії на EF InMemory, сервіс, валідатори, AutoMapper |

### Репозиторії й Unit of Work

| Репозиторій | Спосіб завантаження | Специфічний запит |
|---|---|---|
| `GenericRepository<T>` | — | `GetByIdAsync`, `GetAllAsync`, `AddAsync` (async); `Update`, `Delete` (лише стан у контексті); `ListAsync(spec)`, `CountAsync(spec)` |
| `MovieRepository` | **Eager** — `Include(Genre).Include(Detail).Include(Credits).ThenInclude(Person)` | картка фільму **одним** SQL-запитом |
| `GenreRepository` | **Explicit** — `Entry(genre).Collection(g => g.Movies).Query()…LoadAsync()` | жанр, а потім його фільми **другим** запитом |
| `MovieCreditRepository` | **LINQ to Entities через проміжну сутність** | фільмографія (`MovieCredit → Movie → Genre` з полями зв'язку); головні ролі (фільтр за `Role`, `BillingOrder`) |

`UnitOfWork` об'єднує репозиторії над одним `DbContext` (Scoped). `SaveChangesAsync()` викликається **один раз** наприкінці бізнес-операції. Репозиторії самі нічого не зберігають. Помилки БД перетворюються на доменні: конфлікт RowVersion або UNIQUE → `ConflictException`.

Перевірено в лозі SQL ([`docs/screenshots/lab03-sql-eager-vs-explicit.log`](docs/screenshots/lab03-sql-eager-vs-explicit.log)): eager — **1** запит, explicit — **2**.

### Ендпоінти

| Метод | Шлях | Статуси |
|---|---|---|
| GET | `/api/movies?page=&pageSize=&search=&genreId=&yearFrom=&yearTo=&ageRating=&sortBy=title\|year\|duration&sortDir=asc\|desc` | 200, 400 |
| GET | `/api/movies/{id}` — картка (eager) | 200, 404 |
| POST | `/api/movies` | 201 + Location, 400, 409 (дубль «назва + рік») |
| PUT | `/api/movies/{id}` (з `rowVersion`) | 200, 400, 404, 409 |
| PUT | `/api/movies/{id}/detail` (1:1) | 200, 400, 404 |
| POST | `/api/movies/{id}/credits` (M:N) | 200, 400, 404, 409 (правила титрів) |
| DELETE | `/api/movies/{id}/credits/{personId}/{role}` | 204, 404, 409 |
| DELETE | `/api/movies/{id}` — в архів | 204, 404 |
| GET | `/api/genres` · `/api/genres/{id}` (explicit) | 200, 404 |
| POST · DELETE | `/api/genres` · `/api/genres/{id}` | 201 / 204, 400, 404, 409 |
| GET | `/api/people?page=&pageSize=&search=&bornFrom=&bornTo=&sortBy=name\|birthYear&sortDir=` | 200, 400 |
| GET · POST | `/api/people/{id}` · `/api/people` | 200 / 201, 400, 404 |
| GET | `/api/people/{id}/filmography` (M:N LINQ) | 200, 404 |
| GET | `/api/people/leads?genre=&maxBillingOrder=` (M:N LINQ) | 200, 400 |

### Пагінація, фільтрація, сортування

- **Запит:** `page` (з 1), `pageSize` (10 за замовчуванням, максимум 50), фільтри, `sortBy` / `sortDir`. Сортувати можна лише за полями з білого списку, інше — 400.
- **Відповідь:** `items`, `totalCount`, `page`, `pageSize`, `totalPages`, `hasNext`, `hasPrevious`. Ці ж метадані дублюються в заголовках `X-Pagination-TotalCount`, `X-Pagination-TotalPages`, `X-Pagination-Page`, `X-Pagination-PageSize`.
- **Реалізація:** `MoviesFilterSpec` / `PeopleFilterSpec` описують `Where`, `Include`, `OrderBy`, `Skip` / `Take`. Репозиторій застосовує їх через `WithSpecification()` — це один SQL `… ORDER BY … OFFSET … FETCH`. `CountAsync(spec)` рахує `COUNT(*)` за тими самими критеріями без пагінації. Обидві специфікації працюють через той самий `GenericRepository` без змін у ньому.

### Валідація та помилки

| Рівень | Що перевіряє | Відповідь |
|---|---|---|
| DataAnnotations на DTO | `Required`, `StringLength`, `Range` | 400 `ValidationProblemDetails` (автоматично) |
| FluentValidation (`Catalog.Bll/Validators`, явний виклик у контролерах) | рік випуску, тривалість, віковий рейтинг, формат RowVersion і URL, правила ролей у титрах, білий список сортування, `yearFrom ≤ yearTo` | 400 `ValidationProblemDetails` |
| Сервіси (BLL) | існування жанру / людини, унікальність «назва + рік», жанр без фільмів | 400 / 409 |
| Сутності (Domain) | інваріанти моделі | 409 `DomainException` |

`ExceptionToProblemDetailsHandler`:
- `EntityNotFoundException` → **404**;
- `ValidationException` → **400**;
- `ConflictException` / `DomainException` → **409**;
- решта → **500**, і подробиці віддаються лише в Development.

Кожен виняток логується один раз.

### Логування (Serilog)

Налаштування — розділ `Serilog` в [`appsettings.json`](Services/Catalog/Catalog.Api/appsettings.json):
- **sinks:** Console і File (`logs/catalog-*.json`, compact JSON, ротація щодня);
- **рівні:** Information за замовчуванням; `Microsoft.EntityFrameworkCore.Database.Command` = Information, тож у лог потрапляють SQL-запити EF Core;
- **властивості:** `CorrelationIdMiddleware` додає `CorrelationId` (заголовок `X-Correlation-Id` або згенерований, повертається у відповіді), `RequestPath`, `UserId`; `UseSerilogRequestLogging` пише один рядок на запит.

Рівні змінюються змінними оточення, наприклад `Serilog__MinimumLevel__Default=Warning`.

### Тести

```bash
dotnet test --project Services/Catalog/Catalog.Tests
```

### Самоперевірка з умови

| Перевірка | Результат |
|---|---|
| eager-репозиторій виконує 1 запит, explicit — 2 | ✅ [`lab03-sql-eager-vs-explicit.log`](docs/screenshots/lab03-sql-eager-vs-explicit.log) |
| POST з порожнім Title → 400 з помилками по полях | ✅ знімок нижче |
| повторне створення з тим самим «назва + рік» → 409; неіснуючий Id → 404 ProblemDetails | ✅ |
| `page=2&pageSize=2` → `totalCount` = усі записи (6), а не розмір сторінки | ✅ знімок нижче |
| повторний запуск не дублює seed-дані | ✅ у лозі «Seeding: дані каталогу вже є — пропущено», кількості 6 / 8 незмінні |
| друга специфікація (`PeopleFilterSpec`) працює через той самий репозиторій | ✅ `/api/people?...` |

### Знімки екрана (Лаб. 03)

Aspire Dashboard — `catalog-api` і `CatalogDb` у статусі Running:

![Aspire Dashboard](docs/screenshots/lab03-aspire-dashboard.jpg)

Swagger Catalog API:

![Swagger](docs/screenshots/lab03-swagger.jpg)

Відповідь з пагінацією (`page=2&pageSize=2`):

![Пагінація](docs/screenshots/lab03-pagination.jpg)

400 з помилками валідації (DataAnnotations і FluentValidation):

![Валідація](docs/screenshots/lab03-validation-400.jpg)

## Лаб. 04 — мікросервіс Reviews (Clean Architecture, CQRS + MediatR, MongoDB)

Мікросервіс «Відгуки та обговорення» (Проєкт №3 з Лаб. 01, база `cinema_reviews`). На відміну від тришарової вертикалі Лаб. 02–03, тут доменний шар нічого не знає ні про API, ні про базу даних.

### Схема шарів

```mermaid
flowchart LR
    W["Reviews.WebApi<br/>контролери (ISender), ProblemDetails,<br/>Swagger, Serilog, DI"]
    A["Reviews.Application<br/>Commands / Queries + обробники,<br/>Behaviors, валідатори, DTO, IReviewQueries"]
    I["Reviews.Infrastructure<br/>MongoDbContext, BsonClassMap,<br/>репозиторії, запити, індекси, сідінг"]
    D["Reviews.Domain<br/>BaseEntity, ValueObject, сутності,<br/>Value Objects, IReviewRepository"]
    W --> A
    W -. "лише реєстрація DI" .-> I
    I --> A
    I --> D
    A --> D
```

**Правило залежностей:** стрілки ведуть лише всередину. `Reviews.Domain` не посилається на жоден проєкт, з пакетів має лише `MongoDB.Bson` (тип `ObjectId`), драйвера `MongoDB.Driver` у ньому немає. Infrastructure реалізує інтерфейси, оголошені всередині: `IReviewRepository` / `IDiscussionRepository` / `IMessageRepository` у Domain, `IReviewQueries` / `IDiscussionQueries` в Application.

| Проєкт | Вміст |
|---|---|
| `Reviews.Domain` | `Common/BaseEntity` (`Id: ObjectId`, `CreatedAt`, `UpdatedAt`, `Version`), `Common/ValueObject` (`GetEqualityComponents`). Сутності `Review` (вкладений масив `comments[]`, гнучка схема за `kind`: quick / full / critic), `Comment`, `Discussion` (вкладені `lastMessages[]` ≤ 3), `Message`. Value Objects `Author`, `Rating`, `DiscussionStats`, `MessagePreview`. `DomainException`, `NotFoundException`, `ConflictException`. Інтерфейси репозиторіїв |
| `Reviews.Application` | `Common/Messaging` (`ICommand`, `ICommand<T>`, `IQuery<T>`), `Common/Behaviors` (Logging → Validation → Performance), `Common/Interfaces` (`IReviewQueries`, `IDiscussionQueries`), `Common/Models` (DTO, `PagedResult<T>`, `CursorPage<T>`), профілі AutoMapper. Фічі: `Reviews/Commands` (Create / Update / Delete / AddComment), `Reviews/Queries` (GetById / GetList), `Movies/Queries/GetMovieRating`, `Discussions/Commands` (CreateDiscussion / PostMessage), `Discussions/Queries`. `DependencyInjection.AddApplication()` |
| `Reviews.Infrastructure` | `Persistence/`: `MongoDbOptions`, `MongoDbContext`, `MongoMappings` (BsonClassMap + конвенції), `Serializers/` (`RatingSerializer`, `LowercaseEnumSerializer`), `Repositories/`, `Queries/`. `Seeding/`: `IDataSeeder` + сідери, `IndexCreationService`. `DependencyInjection.AddInfrastructure()` |
| `Reviews.WebApi` | `ReviewsController`, `DiscussionsController`, `MoviesController` (лише `ISender` + AutoMapper для тіл запитів), `ExceptionToProblemDetailsHandler`, `CorrelationIdMiddleware`, `appsettings.{Environment}.json`, health check `/health` |
| `Reviews.Tests` | 29 тестів: правила домену без БД, реальний pipeline MediatR із підмінними репозиторіями, BSON-мапінг без сервера, AutoMapper |

### Запуск

**Через Aspire (рекомендовано).** Піднімає SQL Server, MongoDB і всі три API:

```bash
dotnet run --project Platform.AppHost
```

`reviews-api` отримує порожню БД `cinema_reviews` (рядок підключення `ConnectionStrings__ReviewsDb` від Aspire). На старті він сам створює індекси (`IndexCreationService`) і засіває колекції (`DataSeedingService`). Swagger: http://localhost:5136/swagger. Dashboard: http://localhost:15180.

**Окремо, проти MongoDB з docker compose:**

```bash
docker compose up -d mongo
```

```bash
dotnet run --project Services/Reviews/Reviews.WebApi
```

Налаштування — секція `MongoDb` в `appsettings.json`: `ConnectionString` (з `maxPoolSize`, `serverSelectionTimeoutMS`), `DatabaseName`, `CreateIndexesOnStartup`, `SeedOnStartup`. Окремі значення задано в `appsettings.Development.json`, `appsettings.Staging.json` і `appsettings.Production.json` (у Production сідінг вимкнено, рядок підключення — зі змінної `MongoDb__ConnectionString`). Ключ Lucky Penny для MediatR / AutoMapper — `LuckyPenny__LicenseKey`. Без ключа працює Community-режим: у лозі лише попередження.

### CQRS і pipeline MediatR

Кожна операція API — окрема команда чи запит з окремим обробником. Контролери викликають тільки `ISender`. Обробники команд працюють через інтерфейси репозиторіїв, обробники запитів — через `IReviewQueries` / `IDiscussionQueries`. Ні контролери, ні Application не звертаються до `IMongoCollection`.

| Операція | Тип | Повертає |
|---|---|---|
| `CreateReviewCommand` · `CreateDiscussionCommand` | команда | Id (рядок ObjectId) |
| `UpdateReviewCommand` (версія з `If-Match`) · `AddCommentCommand` · `PostMessageCommand` | команда | DTO |
| `DeleteReviewCommand` | команда | — |
| `GetReviewByIdQuery` · `GetReviewsListQuery` · `GetMovieRatingQuery` | запит | DTO / `PagedResult` |
| `GetDiscussionByIdQuery` · `GetDiscussionsListQuery` · `GetDiscussionMessagesQuery` | запит | DTO / `PagedResult` / `CursorPage` |

Порядок behaviors задано в `AddApplication()` через `AddOpenBehavior`:

1. **LoggingBehavior** — зовнішній. Структуровано логує запит, результат і час. Якщо запит відхилено валідацією, пише «обробник НЕ викликався».
2. **ValidationBehavior** — запускає всі валідатори FluentValidation (разом з асинхронними), збирає всі помилки й кидає `ValidationException` до виклику обробника.
3. **PerformanceBehavior** — найближчий до обробника. Міряє час обробника разом із запитами до MongoDB; понад 500 мс пише Warning.

MongoDB-специфічні правила валідаторів:
- кожен Id перевіряється як ObjectId (`MustBeObjectId`);
- **асинхронне правило із запитом до MongoDB:** глядач ще не залишав відгук на цей фільм (`IReviewRepository.ExistsAsync`);
- **ще одне асинхронне правило:** `replyTo` існує в цьому ж обговоренні.

### MongoDB: мапінг, репозиторії, індекси, сідінг

- **BsonClassMap** (`MongoMappings.Register()`, один раз на старті). Доменні класи не мають BSON-атрибутів. Мапінг налаштовує:
  - конвенції camelCase, `IgnoreExtraElements` (гнучка схема) й `IgnoreIfNull`;
  - приватні поля `_comments`, `_tags`, `_lastMessages` → `comments`, `tags`, `lastMessages`;
  - створення Value Objects через конструктор (`MapCreator`), тож некоректні дані з БД теж не пройдуть;
  - `Rating` ↔ число, `ReviewKind` ↔ `"full"`;
  - дати в UTC.

  Документи мають структуру з Лаб. 01, тому сід-дані — це ті самі файли [`docs/samples/*.json`](docs/samples), підключені як ресурси, без копій.
- **Оптимістична конкурентність.** `ReplaceOne` має фільтр `{ _id, version: очікувана }` і пише `version + 1`. `MatchedCount = 0` → `ConflictException` → 409. Документи зі скриптів Лаб. 01 без поля `version` вважаються версією 0. API віддає версію в `ETag`; `PUT` вимагає `If-Match` (без нього — 428).
- **Читання.** `$project` одразу у форму DTO: `author.displayName` → `authorName`, `$size` коментарів. Список відгуків — один aggregation pipeline `$match` (+ `$text`) → `$facet { items: $sort/$skip/$limit/$project, total: $count }`. Рейтинг фільму — `$match` → `$group`. Повідомлення теми — **курсорна пагінація** (`_id > after`, `limit + 1`).
- **Індекси** (`IndexCreationService`, імена збігаються з `db/p3/collections.js`, тому повторне створення нічого не дублює):
  - `ix_reviews_movie_recent` `{movieId, createdAt}`;
  - `ix_reviews_author` `{author.customerId, createdAt}`;
  - **unique** `ux_reviews_movie_author` `{movieId, author.customerId}`;
  - **text** `tx_reviews_text` `{title, text}`;
  - `ix_discussions_movie`;
  - `ix_messages_discussion`;
  - `ix_messages_discussion_cursor` `{discussionId, _id}`.
- **Сідінг.** `IDataSeeder` на кожну колекцію (`ReviewSeeder`, `DiscussionSeeder`, `MessageSeeder`): `InsertManyAsync`, лише якщо колекція порожня.
- **Health check.** `/health` перевіряє з'єднання з MongoDB (`AspNetCore.HealthChecks.MongoDb`).

### Ендпоінти

| Метод | Шлях | Статуси |
|---|---|---|
| GET | `/api/reviews?movieId=&authorId=&kind=&minRating=&search=&sortBy=newest\|oldest\|rating\|likes&page=&pageSize=` | 200, 400 |
| GET | `/api/reviews/{id}` (+ `ETag`) | 200, 400 (не ObjectId), 404 |
| POST | `/api/reviews` | 201 + `Location: /api/reviews/{ObjectId}`, 400, 409 (унікальний індекс) |
| PUT | `/api/reviews/{id}` + `If-Match: "N"` | 200, 400, 404, 409 (версія), 428 (без If-Match) |
| DELETE | `/api/reviews/{id}` (+ необов'язковий `If-Match`) | 204, 400, 404, 409 |
| POST | `/api/reviews/{id}/comments` | 201, 400 (напр. коментар до quick-відгуку), 404, 409 |
| GET | `/api/movies/{movieId}/rating` | 200, 404 |
| GET · POST | `/api/discussions?movieId=&page=&pageSize=` · `/api/discussions` | 200 / 201, 400 |
| GET | `/api/discussions/{id}` | 200, 400, 404 |
| GET · POST | `/api/discussions/{id}/messages?after=&limit=` (курсор) | 200 / 201, 400, 404 |

### Обробка помилок

`ExceptionToProblemDetailsHandler` (`IExceptionHandler` + `AddProblemDetails`) перетворює винятки на ProblemDetails. Кожен виняток логується один раз:

| Виняток | HTTP |
|---|---|
| `NotFoundException` | 404 |
| `ValidationException` (FluentValidation, з pipeline) | 400, помилки по полях |
| `DomainException` | 400 |
| `ConflictException` (конфлікт версій) | 409 |
| `MongoWriteException` / `MongoBulkWriteException` з `DuplicateKey` | 409 (з назвою індексу) |
| інші `MongoWriteException` | 400 |
| `MongoConnectionException`, таймаут вибору сервера | 503 + `Retry-After` |
| решта | 500 (деталі лише в Development) |

### Тести

```bash
dotnet test --project Services/Reviews/Reviews.Tests
```

### Самоперевірка з умови

| Перевірка | Результат |
|---|---|
| `Reviews.Domain` не має посилань на інші проєкти рішення | ✅ [`Reviews.Domain.csproj`](Services/Reviews/Reviews.Domain/Reviews.Domain.csproj): лише `MongoDB.Bson` |
| жоден контролер і обробник не звертається до `IMongoCollection` | ✅ `IMongoCollection` є лише в `Reviews.Infrastructure` |
| unit-тест: `Review` з Rating = 10 → `DomainException` без БД | ✅ `DomainTests` |
| команда з Rating = 10 → 400 до виклику обробника | ✅ [`lab04-validation-before-handler.log`](docs/screenshots/lab04-validation-before-handler.log): є «обробник НЕ викликався», рядка PerformanceBehavior немає |
| `db.reviews.find()` без приватних полів .NET; `getIndexes()` показує індекси | ✅ [`lab04-mongo-reviews.txt`](docs/screenshots/lab04-mongo-reviews.txt) |
| повторний відгук того самого глядача на той самий фільм відхиляється | ✅ 400 від асинхронного валідатора; при одночасних запитах — 409 «Дублікат» від унікального індексу (20 паралельних POST: 1 × 201, решта 400 / 409, жодного 500) |
| конфлікт версій | ✅ `PUT` зі старим `If-Match` → 409 |
| повторний запуск не дублює seed-дані | ✅ у лозі «Сідінг reviews: колекція вже містить дані — пропущено», кількості 6 / 2 / 4 незмінні |
| MongoDB вимкнена | ✅ 503 + `Retry-After`, `/health` → Unhealthy |

### Знімки екрана (Лаб. 04)

Aspire Dashboard — `mongo`, `ReviewsDb` і `reviews-api` у статусі Running:

![Aspire Dashboard](docs/screenshots/lab04-aspire-dashboard.jpg)

Swagger Reviews API:

![Swagger](docs/screenshots/lab04-swagger.jpg)

## Лаб. 05 — мікросервісна платформа на .NET Aspire (YARP Gateway, Aggregator, OpenTelemetry, Serilog)

Три мікросервіси з Лаб. 02–04 працюють як одна платформа. Її запускає одна команда; клієнт звертається лише до Gateway; сервіси знаходять один одного за логічними іменами; один запит видно в Dashboard і як trace, і за CorrelationId.

### Архітектура

```mermaid
flowchart LR
    C["Клієнт"] -->|"http://localhost:5000"| G["gateway<br/>YARP + CorrelationId"]
    G -->|"/api/aggregator/*"| A["aggregator<br/>Task.WhenAll"]
    G -->|"/api/bookings · sessions · customers"| B["booking-api<br/>Лаб. 02"]
    G -->|"/api/movies · genres · people"| K["catalog-api<br/>Лаб. 03"]
    G -->|"/api/reviews · discussions · movies/{id}/rating"| R["reviews-api<br/>Лаб. 04"]
    A --> B
    A --> K
    A --> R
    B --> SQL1[("SQL Server<br/>CinemaBooking")]
    K --> SQL2[("SQL Server<br/>CinemaCatalog")]
    R --> M[("MongoDB<br/>cinema_reviews")]
```

| Компонент | Що робить |
|---|---|
| `Platform.AppHost` | Оркестрація без бізнес-логіки. Контейнери SQL Server (пароль — параметр-секрет `sql-password`) і MongoDB з томами `cinema-sql-data` / `cinema-mongo-data`. Сервіси реєструються через `AddProject`, БД передаються через `WithReference`. Порядок запуску задано `WaitFor`: БД → сервіси → aggregator → gateway |
| `Platform.ServiceDefaults` | Підключається в кожен сервіс через `AddServiceDefaults()`: Serilog, OpenTelemetry (ASP.NET Core, HttpClient, SqlClient, MongoDB), `CorrelationIdMiddleware` і `CorrelationIdHandler`, health checks `/health` і `/alive`, service discovery, resilience для HttpClient |
| `Platform.ApiGateway` | YARP на порту **5000**. Маршрути й кластери описано в `appsettings.json`, адреси кластерів — логічні імена (`http://booking-api`). Логує рішення про маршрутизацію; рахує метрики `gateway.requests`, `gateway.request.duration`, `gateway.proxy.errors` |
| `Platform.Aggregator` | Typed HttpClients `BookingClient`, `CatalogClient`, `ReviewsClient` (адреса `https+http://` + ім'я ресурсу), паралельні виклики через `Task.WhenAll`, часткові відповіді з `warnings` |
| `Services/*` | Лаб. 02–04 без змін бізнес-логіки (див. «Інтеграція сервісів») |

### Запуск

Потрібні **Docker Desktop** (запущений) і **.NET SDK 10**. Пароль SQL Server один раз зберігається в секретах AppHost:

```bash
dotnet user-secrets set "Parameters:sql-password" "Cinema_Aspire_2026!" --project Platform.AppHost
```

Якщо секрет не задано, Dashboard запитає значення під час першого запуску. Потім уся платформа стартує однією командою:

```bash
dotnet run --project Platform.AppHost
```

- Dashboard: http://localhost:15180 (посилання з токеном — у консолі).
- Gateway: http://localhost:5000 (`GET /` показує таблицю маршрутів).
- Swagger сервісів і агрегатора — у колонці URL Dashboard.

Дані зберігаються в томах між перезапусками. Скрипти Лаб. 01 для `CinemaBooking` виконуються лише при першому створенні БД: якщо БД уже є, `SET NOEXEC ON` вимикає решту батчів. Щоб почати з чистої бази, видаліть томи:

```bash
docker volume rm cinema-sql-data cinema-mongo-data
```

Пароль `sa` зберігається в томі, тому `sql-password` має лишатися тим самим. Пароль MongoDB Aspire генерує й зберігає в user-secrets сам.

### Інтеграція сервісів (мінімальні зміни)

| Сервіс | Що змінено |
|---|---|
| Booking.Api, Catalog.Api, Reviews.WebApi | `Program.cs`: `builder.AddServiceDefaults()` замість власного `UseSerilog`; `app.UseMiddleware<CorrelationIdMiddleware>()` (зі ServiceDefaults); `app.MapDefaultEndpoints()` |
| те саме | `.csproj`: посилання на `Platform.ServiceDefaults` замість пакета `Serilog.AspNetCore`; `appsettings.json`: прибрано власні sinks Serilog (лишилося точкове перевизначення рівня SQL-логів EF Core у Catalog) |
| Catalog.Api, Reviews.WebApi | видалено власні `Logging/CorrelationIdMiddleware.cs` — їх замінила спільна версія з ServiceDefaults |
| Reviews.Infrastructure | один рядок — підписка драйвера на трасування: `settings.ClusterConfigurator = cb => cb.Subscribe(new DiagnosticsActivityEventSubscriber())` |
| Booking.Bll, Catalog.Bll, Reviews.Application | логування бізнес-подій і власні spans (див. нижче); правила й поведінка операцій не змінилися |

Правил і поведінки операцій (BLL, DAL, Domain, Application) не змінено — лише додано телеметрію. Рядки підключення сервіси читають як і раніше: `ConnectionStrings:BookingDb` / `CatalogDb` / `ReviewsDb`. Під Aspire їх передає `WithReference`, без Aspire використовуються резервні значення з `appsettings.json`.

### Gateway (YARP)

| Маршрут | Шлях | Кластер → ресурс | Order |
|---|---|---|---|
| `aggregator` | `/api/aggregator/{**catch-all}` | `aggregator` | 1 |
| `reviews-movie-rating` | `/api/movies/{movieId}/rating` | `reviews` → `reviews-api` | 2 |
| `booking-bookings` · `booking-sessions` · `booking-customers` | `/api/bookings/…` · `/api/sessions/…` · `/api/customers/…` | `booking` → `booking-api` | 10 |
| `catalog-genres` · `catalog-people` | `/api/genres/…` · `/api/people/…` | `catalog` → `catalog-api` | 10 |
| `reviews-reviews` · `reviews-discussions` | `/api/reviews/…` · `/api/discussions/…` | `reviews` → `reviews-api` | 10 |
| `catalog-movies` | `/api/movies/{**catch-all}` | `catalog` → `catalog-api` | 100 |

- **Пріоритет маршрутів.** `/api/movies/*` належить Каталогу, але `/api/movies/{id}/rating` — сервісу відгуків. Тому специфічніший маршрут має менший `Order`.
- **Додаткові налаштування.** Кластери мають `ActivityTimeout`, маршрути — `MaxRequestBodySize` (1 МБ) і `Metadata` (Team, Version). Каталог використовує `LoadBalancingPolicy: RoundRobin`.
- **Service discovery.** `AddServiceDiscoveryDestinationResolver()` замінює `http://booking-api` на реальну адресу від Aspire. Без Aspire адреси беруться з секції `Services` в `appsettings.json`.
- **CorrelationId.** `CorrelationIdMiddleware` стоїть перед `MapReverseProxy()`. Якщо клієнт надіслав `X-Correlation-Id`, той зберігається, інакше генерується GUID; факт генерації логується. YARP копіює заголовок у проксований запит.
- **Логування.** `GatewayLoggingMiddleware` пише один рядок на запит: маршрут, кластер, адреса, статус, тривалість, розмір відповіді. Помилки проксування (таймаут, відмова з'єднання) пишуться як Error з типом помилки. Приклад: [`docs/screenshots/lab05-gateway-routing.log`](docs/screenshots/lab05-gateway-routing.log).

### Aggregator

| Ендпоінт | Основні дані (послідовно) | Паралельно (`Task.WhenAll`) |
|---|---|---|
| `GET /api/aggregator/bookings/{id}/full` — картка бронювання | booking-api: бронювання → сеанс (з нього `movieId`) | catalog-api: фільм · reviews-api: рейтинг · reviews-api: останні відгуки |
| `GET /api/aggregator/movies/{id}/full` — картка фільму | catalog-api: фільм | booking-api: найближчі сеанси · reviews-api: рейтинг · reviews-api: останні відгуки |

- **Часткові відмови.** Кожен необов'язковий виклик обгорнутий у `CallTracker.TryAsync`. Він логує «Calling … → responded in N ms», а відмову перетворює на попередження в `warnings` (одне на сервіс). У `sources` видно статус і тривалість кожного виклику.
- **Коли картки немає.** Основний ресурс не знайдено → 404. Основний сервіс недоступний → 503 + `Retry-After`.
- **Узгодженість.** Агрегатор попереджає, якщо назва фільму в Бронюванні (копія довідника) відрізняється від Каталогу, і відкидає сеанси чи відгуки іншого фільму.
- **JSON.** camelCase, null-поля не серіалізуються. `CancellationToken` передається в усі вихідні виклики.
- **Таймаути.** Зупинений у Dashboard сервіс не відмовляє одразу, а «висить». Тому агрегатор звужує стандартні таймаути resilience через секцію `HttpResilience` в `appsettings.json`: спроба 2 с, загалом 5 с, 1 повтор. Тоді часткова відповідь приходить за ~5 с, а не впирається в 30-секундний таймаут Gateway (504).

### Бізнес-події та власні spans

Кожен бізнес-шар має власний `ActivitySource`, підключений до OpenTelemetry у ServiceDefaults: `Booking.Bll` ([`BookingTelemetry`](Services/Booking/Booking.Bll/Diagnostics/BookingTelemetry.cs)), `Catalog.Bll` ([`CatalogTelemetry`](Services/Catalog/Catalog.Bll/Diagnostics/CatalogTelemetry.cs)) і `Reviews.Application` ([`ReviewsTelemetry`](Services/Reviews/Reviews.Application/Common/Diagnostics/ReviewsTelemetry.cs)). Span операції обгортає її SQL- чи MongoDB-команди. Логи мають структуровані властивості; чутливих даних (TransactionId оплати, email, телефон) у них немає.

| Сервіс | Spans | Бізнес-події в логах (властивості) |
|---|---|---|
| booking-api | `booking.create`, `booking.pay`, `booking.cancel`, `booking.check-in` | бронювання створено / оплачено / скасовано / використано: `BookingId`, `CustomerId`, `SessionId`, `SeatsCount`, `Amount`, `PaymentMethod`, `Status` |
| catalog-api | `movie.create`, `movie.update`, `movie.set-detail`, `movie.add-credit`, `movie.remove-credit`, `movie.archive` | фільм створено / оновлено / в архіві, титри змінено: `MovieId`, `Title`, `ReleaseYear`, `GenreId`, `AgeRating`, `PersonId`, `Role`, `Status` |
| reviews-api | `review.create`, `review.update`, `review.delete`, `review.add-comment`, `discussion.create`, `discussion.post-message` | відгук створено / оновлено / видалено, коментар, тема, повідомлення: `ReviewId`, `MovieId`, `Kind`, `Rating`, `CustomerId`, `Version`, `DiscussionId`, `MessageId` |
| aggregator | `AggregateBookingCard`, `AggregateMovieCard` | «Calling … / responded in N ms» для кожного виклику сервісу |

![Бізнес-span](docs/screenshots/lab05-business-span.jpg)

### Спостережуваність

- **Serilog.** Кожен запис — JSON (`CompactJsonFormatter`) у консолі й `logs/<сервіс>-*.json`. `writeToProviders: true` передає записи провайдеру OpenTelemetry → вкладка **Structured logs**.
  - Властивості: `ServiceName`, `EnvironmentName`, `MachineName`, `ThreadId`, `CorrelationId`, `TraceId`, `SpanId`.
  - Рівні: Debug у Development, Information в інших середовищах. Логи EF Core, HttpClient і Microsoft.* — від Warning.
- **OpenTelemetry.** Spans вхідних запитів (ASP.NET Core), вихідних викликів (HttpClient), SQL (SqlClient — і Dapper, і EF Core) та MongoDB, а також власні spans `AggregateBookingCard` / `AggregateMovieCard`. Метрики: ASP.NET Core, HttpClient, runtime, Gateway.
  - Експорт — OTLP в Aspire Dashboard.
  - Sampling: 100 % у Development, `OpenTelemetry:SamplingRatio` (10 %) в інших середовищах.
- **CorrelationId чи TraceId.** `CorrelationId` створює й передає сам застосунок: заголовок `X-Correlation-Id` у Gateway → YARP → сервіси, а з агрегатора — через `CorrelationIdHandler` у HttpClient. Повертається клієнту в заголовку відповіді. `TraceId` генерує OpenTelemetry для технічного трасування.

### Перевірка (curl)

```bash
curl -i http://localhost:5000/api/bookings/1
```

```bash
curl -i "http://localhost:5000/api/movies?page=1&pageSize=2"
```

```bash
curl -i -H "X-Correlation-Id: demo-001" http://localhost:5000/api/aggregator/bookings/1/full
```

### Самоперевірка з умови

| Перевірка | Результат |
|---|---|
| AppHost запускає все однією командою, у Dashboard 10 ресурсів Running | ✅ знімок нижче |
| `/health` кожного сервісу | ✅ booking, catalog, reviews, aggregator, gateway → Healthy |
| запити через Gateway до всіх сервісів, у відповіді `X-Correlation-Id` | ✅ 12 маршрутів → 200; невідомий шлях → 404 |
| пошук у Dashboard за одним CorrelationId знаходить логи всіх сервісів ланцюжка | ✅ gateway, aggregator, booking-api, catalog-api, reviews-api — знімок нижче |
| trace агрегувального запиту: Gateway → Aggregator → сервіси → БД, SQL- і MongoDB-spans, catalog-api та reviews-api паралельно | ✅ знімок нижче |
| зупинка reviews-api → часткова відповідь з попередженням, а не 500 | ✅ 200 за ~5 с, `warnings: ["reviews-api is unavailable — …"]` ([`lab05-partial-response.json`](docs/screenshots/lab05-partial-response.json)); після запуску сервісу відповідь знову повна |
| у сервісах Лаб. 02–04 змінено лише Program.cs (+ посилання на ServiceDefaults, конфіг Serilog) і додано телеметрію бізнес-операцій | ✅ таблиця «Інтеграція сервісів» |
| логування бізнес-подій і власні spans | ✅ `review.create` → `insert reviews` (MongoDB), `movie.update` → SELECT/UPDATE (SQL) у trace; логи «Створено відгук {ReviewId}…», «Оновлено фільм {MovieId}…» |
| прямий виклик сервісу в обхід Gateway | ✅ сервіс сам генерує CorrelationId; через Gateway зберігається ідентифікатор клієнта й додається лог маршрутизації |
| дані переживають перезапуск AppHost (томи) | ✅ `createdAt` клієнта той самий після рестарту, фільмів у Каталозі так само 6 |

Тести агрегатора (8): паралельність, часткова відмова, 404/503, узгодженість, передача CorrelationId:

```bash
dotnet test --project Platform.Aggregator.Tests
```

### Знімки екрана (Лаб. 05)

Ресурси в статусі Running:

![Ресурси](docs/screenshots/lab05-dashboard-resources.jpg)

Trace агрегувального запиту — Gateway → Aggregator → booking-api (SQL) → паралельно catalog-api (SQL) і reviews-api (MongoDB):

![Trace](docs/screenshots/lab05-trace-aggregator.jpg)

Structured logs, відфільтровані за `CorrelationId = lab05-demo-0001`:

![Логи за CorrelationId](docs/screenshots/lab05-logs-by-correlationid.jpg)

Властивості запису (ServiceName, EnvironmentName, MachineName, ThreadId, CorrelationId; TraceId і SpanId — у блоці «Контекст»):

![Властивості логу](docs/screenshots/lab05-log-properties.jpg)

Зупинений reviews-api: spans з помилками, а Gateway повертає 200 з частковою відповіддю:

![Часткова відмова](docs/screenshots/lab05-trace-reviews-down.jpg)

## Лаб. 06 — gRPC між сервісами та дворівневе кешування (Memory + Redis)

Платформа з Лаб. 05 отримала:
- кеш L1 (пам'ять) → L2 (Redis) → БД у сервісах, дані яких часто читають і рідко змінюють (Каталог, Відгуки);
- gRPC-контракти в усіх трьох сервісах;
- Aggregator, що звертається до сервісів по gRPC і кешує готові відповіді в Redis.

```mermaid
flowchart LR
    G["gateway<br/>REST :5000"] --> A["aggregator<br/>HTTP для клієнтів"]
    A -- "gRPC (HTTP/2)" --> B["booking-api<br/>BookingService"]
    A -- "gRPC (HTTP/2)" --> K["catalog-api<br/>CatalogService"]
    A -- "gRPC (HTTP/2)" --> R["reviews-api<br/>ReviewsService"]
    A -. "кеш агрегату 30 с" .-> RD[("Redis")]
    K -- "L1 пам'ять → L2" --> RD
    R -- "L1 пам'ять → L2" --> RD
    K --> SQL[("SQL Server")]
    B --> SQL
    R --> M[("MongoDB")]
```

### Інфраструктура

- **AppHost.**
  - Redis: `builder.AddRedis("redis").WithDataVolume("cinema-redis-data")`.
  - catalog-api, reviews-api й aggregator отримують `.WithReference(redis).WaitFor(redis)` і рядок підключення `ConnectionStrings:redis`.
- **HTTP/2 для gRPC без TLS.** Кожен сервіс має в `appsettings.json` два endpoint-и Kestrel:
  - `http` — HTTP/1.1, REST через Gateway;
  - `grpc` — `"Protocols": "Http2"`, h2c для внутрішніх викликів.

  Aspire бере їх з конфігурації сервісу й лише підставляє адреси. Окремий endpoint потрібен, бо на звичайному HTTP Kestrel не узгоджує HTTP/2 через ALPN: на спільному endpoint виклик падав з `HTTP_1_1_REQUIRED`.
- **Контракти.** `Services/*/…Api/Protos/*.proto` підключено в сервісах як `<Protobuf … GrpcServices="Server" />`, а в `Platform.Aggregator` — ті самі файли (через `Link`) як `GrpcServices="Client"`.

### Кешування (L1 → L2 → БД)

| | Каталог ([`Catalog.Bll/Caching`](Services/Catalog/Catalog.Bll/Caching)) | Відгуки ([`Reviews.Application/Common/Caching`](Services/Reviews/Reviews.Application/Common/Caching)) |
|---|---|---|
| Що кешується | картка фільму `catalog:movie:{id}`, жанри `catalog:genres:all`, сторінки списку `catalog:movies:list:{версія}:…` | рейтинг фільму `reviews:rating:{movieId}`, відгук `reviews:review:{id}`, сторінки списку `reviews:list:…:v{версія}` |
| Як | `ITwoLevelCache.GetOrCreateAsync` у `MovieService` / `GenreService` (cache-aside) | `CachingBehavior` у pipeline MediatR для запитів з `ICacheableQuery` (Logging → Validation → **Caching** → Performance) |
| Інвалідація | після кожного запису: `RemoveAsync(catalog:movie:{id})` + нова версія списків (`BumpVersionAsync`); жанри — при створенні й видаленні | у командах Create / Update / Delete / AddComment: відгук, рейтинг фільму, версія списків |

- **L1 — `IMemoryCache`:**
  - `SizeLimit` = 20 000 одиниць (одиниця — КБ серіалізованого значення);
  - `CompactionPercentage` 25 %;
  - у кожного запису є `Size`, `SlidingExpiration` (для часто запитуваних), `AbsoluteExpiration` і `Priority`.
- **L2 — `IDistributedCache` поверх Redis** через `builder.AddRedisDistributedCache("redis")`, значення серіалізуються в JSON (System.Text.Json). TTL залежить від типу даних ([`CachePolicy`](Services/Catalog/Catalog.Bll/Caching/CachePolicy.cs)):
  - картка фільму: L1 2/5 хв, L2 30 хв;
  - жанри: L1 10 хв, L2 6 год;
  - списки: L1 1/2 хв, L2 10 хв.

  L1 завжди коротший за L2 (є тест).
- **Шлях читання.** L1 → L2 → БД. Рівні заповнюються на зворотному шляху: значення з Redis кладеться в L1, з БД — в обидва рівні. «Немає даних» не кешується.
- **Без Redis сервіс працює.** Помилка L2 → попередження в лозі, метрика `cache.errors`, і на 30 с L2 пропускається. Таймаути Redis — 1 с. Сервіс відповідає з L1 / БД, а `/health` повертає `Degraded` замість `Unhealthy`, бо health check Redis від Aspire вимкнено: кеш — не критична залежність.
- **Логи** зі структурованими властивостями: `Cache hit {CacheKey} at {CacheLevel}`, `Cache miss {CacheKey}`, `Cache filled {CacheKey}: {SizeBytes} bytes, L1 TTL…, L2 TTL…`, `Cache invalidated {CacheKey}, reason {Reason}`.
- **Метрики** (Meter `Catalog.Cache` / `Reviews.Cache` / `Platform.Aggregator.Cache`, підключено в ServiceDefaults):
  - `cache.hits` / `cache.misses` з тегом `cache.level` (L1 | L2);
  - `cache.invalidations` з причиною;
  - `cache.errors`;
  - `cache.operation.duration`.

  Знімок hit ratio — у `/health` (перевірка `cache`).

### gRPC-сервіси

| Сервіс | Контракт | RPC |
|---|---|---|
| booking-api | [`booking.proto`](Services/Booking/Booking.Api/Protos/booking.proto) (`package booking`, `google.protobuf.Timestamp`, гроші — `DecimalValue {units, nanos}`) | `GetBooking`, `GetSession`, `GetUpcomingSessions` |
| catalog-api | [`catalog.proto`](Services/Catalog/Catalog.Api/Protos/catalog.proto) (`optional` для необов'язкових рядків) | `GetMovie`, `GetMoviesByIds`, `ListGenres` |
| reviews-api | [`reviews.proto`](Services/Reviews/Reviews.WebApi/Protos/reviews.proto) (`map<int32,int32>` для розподілу оцінок) | `GetMovieRating`, `GetLatestReviews`, `GetReview` |

- **Реалізації** (`…Api/Grpc/*GrpcService.cs`) — адаптери над тим самим BLL / MediatR, що й REST-контролери. Тому кеш працює для обох протоколів без дублювання коду.
- **Помилки:**
  - вхідні дані перевіряються, некоректні → `InvalidArgument`;
  - доменні винятки → `RpcException` з точним кодом: NotFound → `NotFound`, валідація → `InvalidArgument`, конфлікт → `FailedPrecondition`;
  - `Internal` не повертається.
- **Реєстрація.** `services.AddDefaultGrpc()` з ServiceDefaults: `AddGrpc` + `GrpcLoggingInterceptor` (серверний interceptor: метод, peer, статус і тривалість — структурованими властивостями; помилки — зі статусом). Плюс `app.MapGrpcService<…>()`.

### Aggregator на gRPC

- **Клієнти.**
  - `AddGrpcClient<…Client>(o => o.Address = new("http://_grpc.catalog-api"))` для кожного сервісу. `_grpc.` вибирає іменований endpoint ресурсу, решту адреси підставляє service discovery.
  - Клієнти будуються на `IHttpClientFactory`, тож ServiceDefaults працюють і тут: resilience, а `CorrelationIdHandler` кладе `X-Correlation-Id` у метадані кожного gRPC-виклику, без окремого коду.
- **[`GrpcPlatformSources`](Platform.Aggregator/Clients/GrpcPlatformSources.cs)** перетворює protobuf-повідомлення на контракти агрегатора. Кожен виклик має `CancellationToken` і deadline 3 с; `NOT_FOUND` → `null`.
- **Агрегація** та сама, що в Лаб. 05: основний ресурс → незалежні виклики паралельно через `Task.WhenAll`.
  - `CallTracker` перехоплює `RpcException` (`Unavailable`, `DeadlineExceeded` тощо) і перетворює на попередження в `warnings`, без 500.
  - HTTP-джерела з Лаб. 05 лишено (`?transport=http`) лише для вимірювання.
- **Кеш агрегату в Redis** ([`AggregatedResponseCache`](Platform.Aggregator/Caching/AggregatedResponseCache.cs)):
  - ключ з параметрів запиту (`aggregator:booking:{id}:full`), перевіряється ДО gRPC-викликів;
  - TTL 30 с — коротший за кеші сервісів, щоб агрегат не був «свіжішим» за власні дані;
  - часткові відповіді (є `warnings`) не кешуються;
  - заголовок `X-Aggregator-Cache: HIT | MISS | BYPASS` (`?useCache=false` — для вимірювань).
- **Трасування.** `AddSource("Grpc.Net.Client")` у ServiceDefaults. Без нього клієнтський span gRPC випадав з ієрархії, і HTTP/2-запити показувалися на верхньому рівні trace.

### Порівняння HTTP (Лаб. 05) і gRPC (Лаб. 06)

[`docs/screenshots/lab06-latency-http-vs-grpc.txt`](docs/screenshots/lab06-latency-http-vs-grpc.txt): 2 × 50 запитів через Gateway на кожен транспорт після прогріву, без кешу агрегату, локальний Aspire.

| Запит | HTTP медіана / p95 | gRPC медіана / p95 |
|---|---|---|
| `/api/aggregator/bookings/1/full` | 25,1 / 29,4 мс | 26,0 / 28,8 мс |
| `/api/aggregator/movies/1/full` | 16,5 / 18,6 мс | 17,2 / 19,8 мс |
| `/api/aggregator/bookings/1/full`, кеш агрегату в Redis | — | 9,5 мс |

**Висновок.** На одній машині з маленькими відповідями gRPC майже не відрізняється від HTTP/1.1 keep-alive. Майже весь час іде на роботу самих сервісів (SQL, MongoDB, логування), а не на транспорт.

- **Перший замір** показав gRPC на ~3 мс повільнішим. Причиною були Debug-логи `Grpc.*` на кожне повідомлення в Development. Після фільтра (`Override("Grpc", Warning)` у ServiceDefaults) різниця ~1 мс.
- **Переваги gRPC** проявляються в мережі з реальною затримкою та за великої кількості викликів: менші бінарні повідомлення, одне HTTP/2-з'єднання з мультиплексуванням, типізований контракт.
- **Найбільший виграш у цій роботі дає кеш:** повторний запит картки фільму займає ~3 мс замість ~35 мс, готова агрегована відповідь — 9,5 мс.

### Самоперевірка з умови

| Перевірка | Результат |
|---|---|
| двічі поспіль той самий фільм — у trace другого запиту немає SQL-span | ✅ перший: Redis `HMGET` → `SELECT` → `HMSET` (34,7 мс); другий: L1, без спанів БД (2,97 мс) |
| PUT → наступний GET повертає оновлені дані | ✅ тривалість 92 → 93 хв одразу після PUT, у лозі `Cache invalidated catalog:movie:3, reason MovieUpdated` + нова версія списків (потім повернуто 92) |
| зупинити Redis — сервіс працює далі (повільніше) | ✅ перший запит 2,4 с (таймаут 1 с + backoff), далі мілісекунди; агрегатор 200; `/health` → `Degraded` зі статистикою кешу |
| gRPC для неіснуючого Id → NotFound, а не Internal | ✅ `gRPC /catalog.CatalogService/GetMovie …: NotFound` (Warning), агрегатор → 404 |
| CorrelationId у метаданих gRPC | ✅ записи interceptor-а в booking-api, catalog-api, reviews-api мають той самий `CorrelationId`, що й запит до Gateway |
| gRPC-spans клієнта й сервера в одному trace | ✅ `AggregateBookingCard` → `Grpc.Net.Client.GrpcOut` → `HTTP POST` → `POST /booking.BookingService/GetBooking` → SQL |
| ненульова метрика попадань у кеш | ✅ `cache.hits` у Metrics (знімок нижче) |
| зміна номера поля в .proto ламає сумісність | пояснення: protobuf кодує поле як «номер + тип», а не ім'я. Якщо змінити, напр., `title = 2` на `title = 20` лише на сервері, старий клієнт не впізнає поле 20: воно потрапить у невідомі поля, і `Title` клієнта лишиться порожнім. Тому номери після публікації не змінюються (поле можна лише додати з новим номером або позначити `reserved`) |

Тести (усього 89): Catalog 29 (кеш: повторне читання без БД, інвалідація, спільний L2 між «репліками», робота без Redis, TTL L1 < L2), Reviews 32 (`CachingBehavior` у pipeline), Aggregator 13 (gRPC через підмінний `CallInvoker`: мапінг повідомлень, NOT_FOUND, UNAVAILABLE / DEADLINE_EXCEEDED → попередження, паралельність).

### Знімки екрана (Лаб. 06)

Ресурси, разом з Redis:

![Ресурси](docs/screenshots/lab06-dashboard-resources.jpg)

Перший запит фільму — промах кешу (Redis + SQL):

![Промах кешу](docs/screenshots/lab06-cache-miss-trace.jpg)

Повторний запит — L1, без SQL-span:

![Попадання в кеш](docs/screenshots/lab06-cache-hit-trace.jpg)

Trace агрегувального запиту з gRPC-spans клієнта й сервера:

![gRPC trace](docs/screenshots/lab06-trace-grpc-aggregator.jpg)

Метрика `cache.hits` (Meter `Catalog.Cache`):

![Метрика кешу](docs/screenshots/lab06-metrics-cache-hits.jpg)

Структуровані логи gRPC і кешу: [`lab06-grpc-and-cache-logs.log`](docs/screenshots/lab06-grpc-and-cache-logs.log).

## Лаб. 07 — стійкість (Polly), бізнес-метрики, health checks

Платформа з Лаб. 06 отримала:
- **resilience-політики** для кожного клієнта Aggregator залежно від того, наскільки критичний сервіс;
- **retry-політику gRPC-каналу** за gRPC-статусами;
- **бізнес-метрики** в усіх сервісах і Aggregator;
- **liveness / readiness** з перевірками SQL Server, MongoDB, Redis і gRPC Health Checking Protocol, на які спирається Aspire.

### Resilience-політики Aggregator

Код: [`Platform.Aggregator/Resilience`](Platform.Aggregator/Resilience).

`ServiceDefaults` дає всім клієнтам стандартний обробник (`ConfigureHttpClientDefaults` → `AddStandardResilienceHandler`). Aggregator **замінює** його для своїх клієнтів методом `AddPlatformResilience(profile)`:
- спершу `RemoveAllResilienceHandlers()`, щоб обробники не нашаровувалися (інакше retry × retry);
- потім `AddStandardResilienceHandler().Configure(...)` з параметрами профілю.

Порядок стратегій лишається стандартним: rate limiter → загальний таймаут → retry → circuit breaker → таймаут спроби.

| Параметр | Каталог — `catalog-critical` | Бронювання — `booking-standard` | Відгуки — `reviews-noncritical` |
|---|---|---|---|
| Роль у картках | без фільму картку не зібрати | основний ресурс картки бронювання, розклад для картки фільму | необов'язкові: без них — часткова відповідь із `warnings` |
| Retry: спроб / базова затримка | 4 / 200 мс | 3 / 300 мс | 1 / 200 мс |
| Backoff | експоненційний + jitter | експоненційний + jitter | експоненційний + jitter |
| Таймаут спроби / загальний | 2 с / 12 с | 3 с / 15 с | **1 с / 3 с** |
| Circuit breaker: FailureRatio / MinimumThroughput | **0,3** / 10 | 0,5 / 10 | **0,7** / 6 |
| SamplingDuration / BreakDuration | 30 с / 15 с | 30 с / 10 с | 20 с / 15 с |
| gRPC-канал: MaxAttempts / InitialBackoff | 4 / 200 мс | 3 / 300 мс | 2 / 200 мс |

**Обґрунтування.**
- **Каталог — критичний.**
  - Більше повторів: тимчасовий збій варто перечекати, бо без фільму відповіді немає взагалі.
  - Найчутливіший запобіжник (30 % відмов): якщо Каталог падає систематично, краще швидко повернути 503, ніж тримати користувача й добивати хворий сервіс.
- **Бронювання — стандартний профіль**, значення близькі до типових.
- **Відгуки — некритичні.**
  - Мінімум повторів і найкоротші таймаути: картка без відгуків краща за повільну картку.
  - Толерантніший запобіжник (70 %): поодинокі збої не відрізають відгуки, а серія відмов розмикає ланцюг і дає fail-fast за ~1 мс.
- **Узгодженість.**
  - `TotalTimeout ≥ AttemptTimeout × (спроби + 1) + затримки`, інакше повтори не встигнуть виконатися.
  - `SamplingDuration ≥ 2 × AttemptTimeout` — цього вимагає валідація Polly.
- **Логи подій.**
  - `OnRetry` → Warning `Retry {AttemptNumber} for {ResilienceProfile}`.
  - `OnOpened` → Error `Circuit OPENED`.
  - `OnHalfOpened` → Warning.
  - `OnClosed` → Information.
  - Крім цього, Polly пише власну телеметрію: лог `Resilience event occurred` і метрику `resilience.polly.strategy.events` (Meter `Polly`, тег `event.name`).

**gRPC і повтори.**
- **POST.** gRPC надсилає *кожен* виклик як HTTP POST. Стандартний `DisableForUnsafeHttpMethods()` не повторює POST, тому для gRPC-клієнтів він вимкнений (`idempotentPost: true`): усі RPC Aggregator — читання, тож їх безпечно повторювати. Для REST-клієнтів (`?transport=http`) POST / PUT / DELETE не повторюються.
- **Retry каналу** (`AddGrpcRetryPolicy`, `ServiceConfig.MethodConfigs.RetryPolicy`) працює за gRPC-статусами `UNAVAILABLE` і `RESOURCE_EXHAUSTED`. HTTP-обробник їх не бачить, бо помилка gRPC приходить статусом у трейлерах відповіді з HTTP 200.
- **Множення повторів.** Канальний retry стоїть над HTTP-обробником, тож теоретично спроб до `GrpcMaxAttempts × (MaxRetryAttempts + 1)`.
  - На практиці це обмежено. Транспортні збої Polly повторює сам і після вичерпання віддає `Internal`, який канал не повторює. Канал повторює лише відповіді, де сам сервіс повернув `UNAVAILABLE`.
  - Над усім стоїть deadline виклику 3 с з Лаб. 06. Для gRPC саме він — фактична загальна межа часу, тож вона менша за `TotalTimeout` профілів Каталогу й Бронювання.

### Бізнес-метрики

Метрики створено через `IMeterFactory`. Meter-и підключено в ServiceDefaults (`.AddMeter(...)`). Значення тегів — короткі фіксовані набори, без Id, щоб не роздувати кардинальність. Гістограми фіксують і успіх, і невдачу через хелпер `MeasureAsync`, що ставить тег `status` = `success | failure`.

| Meter | Інструмент | Тип | Теги |
|---|---|---|---|
| `Booking.Api` | `bookings.created` | Counter | `booking.status` |
| | `bookings.paid` | Counter | `payment.method` (card \| online \| cash) |
| | `bookings.cancelled`, `bookings.checked_in`, `tickets.sold` | Counter | — |
| | `bookings.operation.duration` | Histogram, мс | `operation` (create \| pay \| cancel \| check-in), `status` |
| | `sessions.upcoming` | ObservableGauge | — (оновлює `BookingSnapshotService` раз на 30 с) |
| | `bookings.operations.in_flight` | ObservableGauge | — |
| `Catalog.Api` | `movies.created` | Counter | `age.rating` |
| | `movies.updated` | Counter | `change` |
| | `movies.card.requests` | Counter | `protocol` (rest \| grpc) |
| | `catalog.operation.duration` | Histogram, мс | `operation`, `status` |
| | `catalog.cache.l1.entries`, `catalog.cache.l1.size` | ObservableGauge | — (`IMemoryCache.GetCurrentStatistics`) |
| `Reviews.WebApi` | `reviews.created` | Counter | `review.kind` (quick \| full \| critic), `review.rating` (1..5) |
| | `reviews.updated`, `reviews.deleted`, `reviews.comments.added`, `discussions.messages.posted` | Counter | — |
| | `reviews.operation.duration` | Histogram, мс | `operation`, `status` |
| | `reviews.cache.l1.entries` | ObservableGauge | — |
| `Platform.Aggregator` | `aggregator.cards` | Counter | `card` (booking \| movie), `result` (full \| partial \| not_found \| unavailable), `transport` (grpc \| http) |
| | `aggregator.card.duration` | Histogram, мс | `card`, `result`, `transport` |
| | `aggregator.requests.in_flight` | ObservableGauge | — |
| `Polly` | `resilience.polly.strategy.events` | Counter (Polly) | `event.name`, `pipeline.name` |

### Health checks

[`ServiceDefaults`](Platform.ServiceDefaults/Extensions.cs) публікує ендпоінти в усіх середовищах. Відповідь — JSON зі статусом, тривалістю, тегами, помилкою й даними кожної перевірки.

| Ендпоінт | Які перевірки | Навіщо |
|---|---|---|
| `/health/live` | тег `live` (лише `self`) | процес живий. Залежності НЕ перевіряються: падіння БД не повинне призводити до перезапуску сервісу |
| `/health/ready` | тег `ready` | чи готовий сервіс приймати трафік: БД, кеш, залежні сервіси. 503, якщо `Unhealthy` |
| `/health` | усі | діагностика, разом зі статистикою кешу |
| `/alive` | тег `live` | сумісність із шаблоном Aspire |

| Сервіс | Перевірка | Статус при збої | Теги |
|---|---|---|---|
| booking-api | `booking-db`: SQL Server, `SELECT 1;`, 5 с | Unhealthy | database, sql, ready |
| catalog-api | `catalog-db`: SQL Server | Unhealthy | database, sql, ready |
| | `redis-cache`: Redis, 3 с | **Degraded** | cache, redis, ready |
| | `cache`: hit ratio L1 / L2 | Degraded | cache |
| reviews-api | `reviews-db`: MongoDB `ping`, 5 с | Unhealthy | database, mongodb, ready |
| | `redis-cache`, `cache` | Degraded | як у Каталогу |
| aggregator | `catalog-api-grpc`, `booking-api-grpc`: gRPC Health Checking Protocol, deadline 2 с | Unhealthy | grpc, downstream, ready |
| | `reviews-api-grpc` | **Degraded** | некритичний сервіс |
| | `redis-cache` | Degraded | cache, redis, ready |

- **Redis — `Degraded`, а не `Unhealthy`.** Без кешу сервіси працюють (повільніше), тож трафік з них знімати не треба: `/health/ready` повертає 200 зі статусом `Degraded`.
- **gRPC Health Checking Protocol.**
  - Кожен сервіс реєструє `AddGrpcHealthChecks()` + `MapGrpcHealthChecksService()`.
  - Aggregator викликає `grpc.health.v1.Health/Check` через окремий іменований клієнт без resilience-обробників, бо health check має відповідати швидко й чесно.
  - На gRPC-статус відображено лише перевірки з тегом `database` (`GrpcHealthChecksOptions.Services.Map`). Без цього `Degraded` від Redis ставав `NOT_SERVING`, і Aggregator помилково вважав Каталог недоступним.
- **Aspire.**
  - `WithHttpHealthCheck("/health/ready", endpointName: "http")` для booking-api, catalog-api, reviews-api, aggregator і gateway.
  - `WaitFor` чекає статусу `Healthy`, тож Gateway стартує після Aggregator, а той — після сервісів.
  - У Dashboard видно стан кожного ресурсу.

### Самоперевірка з умови

| Перевірка | Результат |
|---|---|
| зупинити reviews-api → Aggregator повертає часткову відповідь, а не 500 | ✅ `200` з `warnings: ["reviews-api is unavailable …"]`, решта картки на місці |
| retry видно в логах | ✅ `OnTimeout` (спроба 1 с) → `OnRetry` + `Retry 1 for reviews-noncritical after ~200 ms` ([лог](docs/screenshots/lab07-resilience-logs.log)) |
| circuit breaker розмикається → fail-fast | ✅ запит 1 — 2,4 с, запит 2 — 1,2 с і `OnCircuitOpened` (`Circuit OPENED for reviews-noncritical on 15 s`), далі ~20 мс (`BrokenCircuitException`, виклик відгуків — 0 мс) |
| після відновлення ланцюг замикається | ✅ reviews-api запущено, через 15 с: `OnCircuitHalfOpened` → пробний запит успішний → `Circuit CLOSED`. Паралельний виклик у HalfOpen отримав `BrokenCircuit` (пропускається лише 1 пробний запит), тож перша відповідь ще часткова, наступні — повні |
| бізнес-метрики в Dashboard | ✅ після сценарію (сеанс, 5 бронювань, 3 оплати, 1 скасування, 1 конфлікт 409): `bookings.created`, `bookings.paid{payment.method}`, `tickets.sold`, гістограма зі `status=failure` для 409 |
| зупинити Redis → `/health/ready` = `Degraded`, сервіс працює | ✅ catalog-api і reviews-api: HTTP 200, `"status": "Degraded"`, `redis-cache` — Degraded; запити обслуговуються з L1 / БД |
| зупинити SQL Server → liveness 200, readiness 503 | ✅ booking-api: `/health/live` 200 за ~10 мс, `/health/ready` 503 (`booking-db: Unhealthy`) ([вивід](docs/screenshots/lab07-health-live-vs-ready.txt)) |
| усі ресурси Healthy у Dashboard | ✅ знімок нижче |

**Безпека залежностей.** Під час роботи NuGet повідомив про нові вразливості, тому оновлено:
- Aspire 13.6.1 → **13.6.5** (AppHost SDK, `Aspire.Hosting.*`, клієнтські пакети), зокрема критична вразливість Dashboard;
- AutoMapper 16.2.0 → 16.3.0;
- `System.Security.Cryptography.Pkcs` закріплено на 10.0.14 у Booking.Dal.

Тести: Booking 15, Catalog 29, Reviews 32, Aggregator 13.

### Знімки екрана (Лаб. 07)

Усі ресурси `Healthy` (перевірка `/health/ready`):

![Ресурси](docs/screenshots/lab07-resources-healthy.jpg)

`/health/ready` зі статусом `Degraded` при зупиненому Redis:

![Degraded](docs/screenshots/lab07-health-ready-degraded.jpg)

Бізнес-метрики (Meter `Booking.Api`):

![Бізнес-метрики](docs/screenshots/lab07-metrics-business.jpg)

Події Polly: `OnTimeout`, `OnRetry`, `OnCircuitOpened` (`resilience.polly.strategy.events`):

![Події Polly](docs/screenshots/lab07-metrics-polly-events.jpg)

Логи resilience-подій: [`lab07-resilience-logs.log`](docs/screenshots/lab07-resilience-logs.log). Liveness проти readiness: [`lab07-health-live-vs-ready.txt`](docs/screenshots/lab07-health-live-vs-ready.txt).

## Лаб. 08 — подієва архітектура з RabbitMQ

У Лаб. 01 для дубльованих полів записано політику «копія, оновлюється подіями з Каталогу». Тут цей механізм реалізовано:
- **Каталог** публікує integration events про зміни фільму;
- **Бронювання** оновлює локальний довідник `dbo.Movies`, але не знімки в бронюваннях (`Bookings.MovieTitle`) і не ціни квитків;
- **Відгуки** оновлюють `movieTitle` в усіх відгуках і обговореннях фільму.

```mermaid
flowchart LR
    C["catalog-api<br/>MovieService"] -- "SaveChanges:<br/>Movies + IntegrationEventLog" --> CDB[("CinemaCatalog")]
    C -- "publish (confirm)" --> X{{"catalog-events<br/>topic"}}
    O["OutboxPublisherService"] -. "дошле неопубліковані" .-> X
    X -- "movie.*" --> QB["booking.catalog-sync"]
    X -- "movie.renamed" --> QR["reviews.catalog-sync"]
    QB --> B["booking-api<br/>CatalogEventsConsumer"] --> BDB[("CinemaBooking<br/>Movies + ProcessedEvents")]
    QR --> R["reviews-api<br/>CatalogEventsConsumer"] --> RDB[("cinema_reviews<br/>reviews, discussions, processedEvents")]
    QB -. "nack / вичерпано повтори" .-> DLX{{"catalog-events.dlx<br/>direct"}}
    QR -.-> DLX
    DLX --> DB1["booking.catalog-sync.dlq"]
    DLX --> DR1["reviews.catalog-sync.dlq"]
```

### Брокер і підключення

- **AppHost:** `AddRabbitMQ("messaging").WithDataVolume("cinema-rabbitmq-data").WithManagementPlugin(port: 15672)`.
  - catalog-api, booking-api і reviews-api отримують `.WithReference(rabbit).WaitFor(rabbit)`.
  - Облікові дані генерує Aspire.
  - Management UI: http://localhost:15672, логін і пароль — у Dashboard, ресурс `messaging` → Parameters.
- **Сервіси:**
  - `builder.AddRabbitMQClient("messaging", s => s.DisableTracing = true)` у `Program.cs` кожного сервісу. Це пакет `Aspire.RabbitMQ.Client`: один `IConnection` на застосунок і health check.
  - Канали `IChannel` створюються окремо під операції. Використовується `RabbitMQ.Client` 7.2.2 з асинхронним API (`BasicPublishAsync`, `BasicConsumeAsync`, `BasicAckAsync`).
  - Вбудоване трасування клієнта вимкнено, бо контекст передається вручну (див. нижче).
- **[`Platform.EventBus`](Platform.EventBus)** — спільна бібліотека шини:

  | Тека | Що там |
  |---|---|
  | `Abstractions/` | `IntegrationEvent`, `IEventPublisher`, `IIntegrationEventHandler<T>`, `NonRetryableEventException`, імена заголовків |
  | `Events/` | контракти подій Каталогу та ключі маршрутизації |
  | `Topology/` | декларативна топологія |
  | `Publishing/` | `RabbitMqEventPublisher` |
  | `Consuming/` | базовий `RabbitMqConsumer` (BackgroundService) і `MessageContext` |
  | `Diagnostics/` | `TracePropagation`, `MessagingMetrics` |
  | `Serialization/` | `EventJson` |

### Топологія

Топологію оголошують у коді під час старту: publisher — свій exchange, consumer — свою чергу. Повторне оголошення безпечне.

| Exchange / черга | Тип | Bindings / аргументи |
|---|---|---|
| `catalog-events` | topic, durable | — |
| `booking.catalog-sync` | durable | `movie.*` (усі події фільмів); `x-dead-letter-exchange = catalog-events.dlx`, `x-dead-letter-routing-key = booking.catalog-sync` |
| `reviews.catalog-sync` | durable | лише `movie.renamed`: Відгукам потрібна тільки назва, решту відсіює сам topic exchange |
| `catalog-events.dlx` | direct, durable | — |
| `booking.catalog-sync.dlq`, `reviews.catalog-sync.dlq` | durable | прив'язані до DLX ключем = назва основної черги |

DLX має тип **direct**, а не fanout. З fanout-DLX кожна DLQ отримувала б невдалі повідомлення всіх черг, а так кожен сервіс бачить у своїй DLQ лише свої.

Кілька екземплярів одного сервісу читають одну чергу як competing consumers. Різні сервіси мають різні черги, тож кожен отримує подію незалежно (fan-out).

### Події

Контракти: [`Platform.EventBus/Events/CatalogEvents.cs`](Platform.EventBus/Events/CatalogEvents.cs).

**Базовий тип** `IntegrationEvent` — record, тобто незмінний (лише `init`) і з порівнянням за значенням. Поля:
- `EventId` (Guid) — ключ ідемпотентності й `MessageId`;
- `OccurredAt` — час бізнес-факту;
- `CorrelationId` — з Лаб. 05;
- `SchemaVersion`.

| Подія | Ключ | Коли | Хто споживає |
|---|---|---|---|
| `MovieCreatedEvent` | `movie.created` | новий фільм | Бронювання: новий рядок `Movies` |
| `MovieRenamedEvent` | `movie.renamed` | змінилась назва | Бронювання: `Movies.Title`; Відгуки: `movieTitle` у `reviews` і `discussions` |
| `MovieScreeningInfoChangedEvent` | `movie.screening_changed` | тривалість / віковий рейтинг (аналог `ProductPriceChanged` з eShop) | Бронювання: `Movies.DurationMinutes`, `AgeRating` |
| `MovieArchivedEvent` | `movie.archived` | фільм у архіві (м'яке видалення) | Бронювання: `Movies.IsArchived = 1`, нові сеанси заборонені |

**Події самодостатні:** кожна несе повний знімок полів, які копіює споживач. Тому Бронювання може створити копію навіть фільму, про який ще не чуло, і не звертається до Каталогу.

**Формат повідомлення:**
- JSON (System.Text.Json, camelCase, кирилиця без `\uXXXX`).
- `BasicProperties`:
  - `Persistent = true`;
  - `ContentType = application/json`;
  - `MessageId = EventId`;
  - `Type` = ім'я класу події;
  - `CorrelationId`, `Timestamp`, `AppId`.
- Заголовки:
  - `x-correlation-id`, `x-schema-version`, `x-occurred-at`, `x-source`;
  - `traceparent` / `tracestate` для трасування;
  - `x-retry-count` і `x-last-error` — при повторах.
- Нові поля можна лише додавати: споживач ігнорує невідомі (`UnmappedMemberHandling.Skip`), а наявні поля не перейменовуються.

### Публікація після збереження (Transactional Outbox)

[`MovieService`](Services/Catalog/Catalog.Bll/Services/MovieService.cs) → [`ICatalogIntegrationEventService`](Services/Catalog/Catalog.Bll/IntegrationEvents/ICatalogIntegrationEventService.cs) → [`Catalog.Api/IntegrationEvents`](Services/Catalog/Catalog.Api/IntegrationEvents):

1. `events.AddEvent(...)` — подія записується в таблицю `IntegrationEventLog` (міграція `Lab08_IntegrationEventLog`) **тим самим** Unit of Work.
2. `uow.SaveChangesAsync()` — зміни фільму й запис outbox фіксуються **однією транзакцією**. Для нового фільму, де Id генерує БД, використовується `ExecuteInTransactionAsync`: фільм, потім подія з його Id, потім коміт.
3. `events.PublishPendingAsync()` — **лише після** успішного збереження подія публікується в канал із publisher confirms, і запис позначається `Published`.

Що відбувається при збоях:
- **Не вдалося зберегти** (наприклад, 409 через RowVersion): виняток перериває операцію, і події немає ні в БД, ні в брокері.
- **Брокер недоступний або застосунок упав між комітом і публікацією:** подія лишається `NotPublished`. [`OutboxPublisherService`](Services/Catalog/Catalog.Api/IntegrationEvents/OutboxPublisherService.cs) раз на 5 с публікує такі події з тим самим `EventId` і збереженим `traceparent`. Подія не губиться, а дублікати відсікають ідемпотентні споживачі.

### Споживачі

[`RabbitMqConsumer`](Platform.EventBus/Consuming/RabbitMqConsumer.cs) — базовий `BackgroundService`. Сервіси мають свої підкласи `CatalogEventsConsumer` в `…/IntegrationEvents/`.

Під час старту:
- канал;
- оголошення топології;
- `BasicQos(prefetch 10)`;
- `AsyncEventingBasicConsumer`;
- `BasicConsumeAsync(autoAck: false)`.

Зупинка: `BasicCancel`, потім очікування повідомлень в обробці, потім закриття каналів. Непідтверджені повідомлення брокер поверне в чергу.

Обробка одного повідомлення:
1. Відновлюється контекст трасування, створюється Activity типу `Consumer` і log scope з `EventId`, `EventType`, `CorrelationId` та чергою.
2. Тип події визначається за `BasicProperties.Type`, далі десеріалізація.
3. Окремий обробник на кожен тип (`IIntegrationEventHandler<T>`, Scoped, у власному scope повідомлення).
4. Рішення щодо повідомлення:

| Результат | Дія |
|---|---|
| успіх або дублікат | `BasicAckAsync` |
| некоректний JSON, невідомий тип, невалідні дані, порушення обмежень БД (`NonRetryableEventException`) | одразу `BasicNackAsync(requeue: false)` → DLX → DLQ |
| тимчасовий збій (БД недоступна, таймаут) | копія з `x-retry-count + 1` публікується через default exchange прямо у **свою** чергу, оригінал підтверджується після confirm копії. Затримки 2 / 10 / 30 с, максимум 3 повтори, потім DLQ |

**Чому не `requeue: true`:** повернене повідомлення приходить без змін, бо заголовки змінити не можна. Лічильник би не зростав, і повтори йшли б нескінченно й без пауз.

**Чому копія йде не у вихідний exchange:** звідти вона потрапила б і в черги інших сервісів.

**Чому затримки саме 2 / 10 / 30 с.** Спершу були 1 / 2 / 4 с, і на стенді всі три повтори вичерпувалися ще до того, як перезапущений SQL Server знову приймав з'єднання. Причини:
- рестарт SQL Server триває 10–20 с;
- SqlClient після невдалого з'єднання кілька секунд одразу відхиляє нові (blocking period пулу).

Вікно ~40 с переживає перезапуск БД. Затримка тримає лише цей споживач, черга при цьому не губить повідомлень.

### Ідемпотентність і реплікація

**Бронювання** ([`MovieCopyHandlers.cs`](Services/Booking/Booking.Api/IntegrationEvents/MovieCopyHandlers.cs)). Міграція [`001_Lab08_CatalogSync.sql`](Services/Booking/Booking.Dal/Migrations/001_Lab08_CatalogSync.sql) застосовується під час старту через `SchemaMigrator` з історією в `dbo.SchemaMigrations`.

Обробник працює в одній транзакції Unit of Work:
1. `INSERT dbo.ProcessedEvents (EventId PK)` з `UPDLOCK, HOLDLOCK`. Якщо рядок уже є — це дублікат: rollback і пропуск.
2. `MERGE dbo.Movies` з умовою `CatalogUpdatedAt <= @OccurredAt`. Застаріла подія, що прийшла пізніше (out-of-order), не перезаписує новіші дані.
3. Commit — обидва записи разом.

Не змінюються:
- `Bookings.MovieTitle` — знімок на квитку;
- `Tickets.Price` (як `OrderItems.UnitPrice` в eShop).

**Відгуки** ([`SyncMovieTitleCommand`](Services/Reviews/Reviews.Application/Movies/Commands/SyncMovieTitle/SyncMovieTitleCommand.cs)). Споживач перетворює подію на команду MediatR, тож вона проходить той самий pipeline, що й HTTP-команди.

Контейнер MongoDB в Aspire — standalone `mongod`, а багатодокументні транзакції потребують replica set. Тому ідемпотентним зроблено кожен крок окремо:
1. `processedEvents` (`_id = EventId`, TTL 30 днів) — якщо EventId є, це дублікат;
2. `catalogMovies` — умовний upsert за часом події (захист від out-of-order);
3. `updateMany { movieId } $set movieTitle` у `reviews` і `discussions` — повторне виконання дає той самий стан;
4. інвалідація кешу: картки відгуків, рейтинг, версія списків;
5. запис EventId.

Падіння між кроками 3 і 5 призведе лише до повторення кроку 3 з тим самим результатом.

### Трасування через брокер

[`TracePropagation`](Platform.EventBus/Diagnostics/TracePropagation.cs), ActivitySource `Platform.Messaging` (підключено в ServiceDefaults через `AddSource`):
- **Публікація:** span `catalog-events publish` (Producer). Пропагатор OpenTelemetry записує W3C `traceparent` і `tracestate`, а також baggage в заголовки.
- **Outbox:** span будується від збереженого `traceparent` операції, що створила подію.
- **Споживач:** `Extract` із заголовків (значення приходять як `byte[]`), потім Activity `<черга> process` (Consumer) з тегами `messaging.system`, `messaging.destination.name`, `messaging.message.id`, `messaging.rabbitmq.destination.routing_key`, `event.type`, `correlation.id`.
- SQL- і Mongo-spans обробника стають його нащадками.

Підсумок — один trace: `PUT /api/movies/{id}` → `movie.update` → SQL → `catalog-events publish` → `booking.catalog-sync process` → SQL та `reviews.catalog-sync process` → MongoDB.

### Метрики й логи

**Метрики:** Meter `Platform.Messaging`.
- `messaging.published` з тегами `event.type`, `result`;
- `messaging.consumed` з тегом `result` = `ack | duplicate | retry | dead_letter`;
- `messaging.process.duration`;
- gauge **`messaging.dlq.depth`** — глибина DLQ кожного споживача, оновлюється раз на 15 с. Якщо DLQ не порожня, додатково пишеться Warning у лог.

**Логи** структуровані:
- `Published {EventType} {EventId} to {Exchange}/{RoutingKey}, CorrelationId {CorrelationId}`;
- `Received …`, `Acked … ({Result})`;
- `Duplicate event {EventType} {EventId} for movie {MovieId} skipped`;
- `Movie copy {MovieId} updated by {EventType} {EventId}: {Change}`;
- `Message {EventId} ({EventType}) retry {Attempt}/{MaxRetries} in {DelayMs} ms: {Reason}` (Warning, зі stack trace);
- `Message {EventId} … sent to DLQ {DeadLetterQueue}: {DeadLetterReason}` (Error).

Кожен запис обробки має в scope `EventId`, `EventType`, `CorrelationId`, `MessagingQueue` і `RetryCount`, тож у Dashboard логи фільтруються за `CorrelationId`.

### Самоперевірка з умови

Сценарії виконано на запущеній платформі. Логи всіх сценаріїв: [`lab08-events-logs.log`](docs/screenshots/lab08-events-logs.log). Тривалість фільму — наш аналог «ціни товару».

| Перевірка | Результат |
|---|---|
| змінити «ціну» (тривалість) і назву в Каталозі | ✅ `PUT /api/movies/1`: назва «Карпатський експрес» → «… Режисерська версія», 118 → 124 хв. Подій дві: `MovieRenamedEvent` і `MovieScreeningInfoChangedEvent`. Обидві в outbox (`State = 1`, `CorrelationId lab08-rename`, `TraceParent` збережено). Менш ніж за секунду після запиту (~0,1 с після публікації) копія `dbo.Movies` у Бронюванні має нову назву і 124 хв (`CatalogUpdatedAt` = час події) |
| ціни / знімки в оформлених бронюваннях не змінюються | ✅ `Bookings.MovieTitle` в усіх 7 бронюваннях фільму лишився «Карпатський експрес» (знімок на квитку) |
| нова назва в усіх відгуках | ✅ reviews-api: `Movie 1 renamed … : 2 reviews, 1 discussions updated`; API повертає нову `movieTitle` |
| та сама подія двічі (той самий EventId) | ✅ `Duplicate event MovieRenamedEvent 5e1468cf… skipped` і `Acked … (duplicate)` в обох сервісах. `ProcessedEvents` — так само 2 рядки, `SyncedAt` копії не змінився |
| зупинити booking-api, змінити кілька цін, запустити | ✅ 3 зміни тривалості (фільми 2, 3, 6) чекали в `booking.catalog-sync`: Ready 3, consumers 0 (знімок). Після запуску всі оброблено за ~0,2 с |
| некоректний JSON через Management UI → DLQ | ✅ `Message 1111… sent to DLQ booking.catalog-sync.dlq: permanent failure, retries 0`. У DLQ видно `x-death` (reason `rejected`, queue `booking.catalog-sync`) |
| зупинка SQL Server на час обробки → повтори в логах | ✅ `retry 1/3 in 2000 ms`, `retry 2/3 in 10000 ms`, `retry 3/3 in 30000 ms` (Warning з причиною). Після запуску SQL третя спроба успішна (`Movie copy 4 updated … 134 → 131 хв`). Якщо БД не повертається, після 3 спроб — `retries exhausted (3/3)` → DLQ |
| наскрізний trace | ✅ один trace (8 ресурсів, 36 spans): `PUT /api/movies/{id}` → `movie.update` → `INSERT IntegrationEventLog` → `catalog-events` (publish) → `booking.catalog-sync` (process) → `INSERT … ProcessedEvents` / `MERGE Movies`, а паралельно `reviews.catalog-sync` → `movie.sync-title` → MongoDB |
| durable / persistent | ✅ після повного перезапуску платформи DLQ зберегли повідомлення (том `cinema-rabbitmq-data`) |

**Тести** (усього 113):
- Catalog 35 — події при перейменуванні та зміні тривалості, публікація лише після SaveChanges, без публікації при 409, незмінність подій;
- Booking 20 — нова подія в одній транзакції, дублікат, невалідні дані → `NonRetryableEventException`, тимчасовий збій → rollback і повтор;
- Reviews 36 — Applied / Duplicate / Stale, порядок «зміни → EventId»;
- EventBus 9 — camelCase JSON, ігнорування нових полів, пошкоджений JSON, `traceparent` через «брокер» (той самий TraceId, батько — span публікації), `x-retry-count`, DLQ на кожну чергу;
- Aggregator 13.

### Знімки екрана (Лаб. 08)

Ресурси разом із RabbitMQ (`messaging`):

![Ресурси](docs/screenshots/lab08-resources.jpg)

Exchange `catalog-events` (topic) і bindings: `movie.*` → booking, `movie.renamed` → reviews:

![Exchange і bindings](docs/screenshots/lab08-mq-exchange-bindings.jpg)

Черги й DLQ; booking-api зупинено — 3 події чекають у `booking.catalog-sync`:

![Черги](docs/screenshots/lab08-mq-queues-booking-offline.jpg)

Наскрізний trace HTTP → Publish → Consume → DB:

![Trace](docs/screenshots/lab08-trace-http-publish-consume-db.jpg)

Некоректний JSON, надісланий через Management UI:

![Публікація некоректного JSON](docs/screenshots/lab08-mq-publish-bad-json.jpg)

…і він у DLQ із заголовком `x-death`:

![Повідомлення в DLQ](docs/screenshots/lab08-mq-dlq-message.jpg)

Метрика `messaging.consumed` з результатами `ack` / `retry` / `dead_letter`:

![Метрики шини](docs/screenshots/lab08-metrics-messaging.jpg)

## Лаб. 09 — аутентифікація та авторизація: Identity + JWT, IdentityServer, Keycloak + Pulumi

Платформу захищено трьома Identity Provider-ами (прогресія складності, а не вибір одного). Єдиною точкою входу лишається Gateway.

| Підхід | Де | Хто видає токен | Як сервіс його перевіряє |
|---|---|---|---|
| ASP.NET Identity + JWT | [`Services/Auth/Auth.Api`](Services/Auth/Auth.Api), база `IdentityDb` | `POST /auth/login` | HMAC-SHA256, спільний секрет (параметр AppHost `jwt-secret`), `iss = cinema-auth` |
| Duende IdentityServer | [`Platform.IdentityServer`](Platform.IdentityServer), окремий SQL Server `identityserver-sql` → `IdentityServerDb` | `/connect/token` (Authorization Code, Client Credentials) | `Authority = http://localhost:5010`, ключі з `/.well-known/openid-configuration`, `Audience = booking_api` … |
| Keycloak + Pulumi | ресурс `keycloak` в AppHost; realm описано в [`infra/keycloak`](infra/keycloak) | realm `CinemaRealm`; RPT з `authorization.permissions` | `AddKeycloakJwtBearer` (service discovery Aspire), `Audience = booking-api` … |

```mermaid
flowchart LR
    C["Клієнт / Postman"] -->|Bearer JWT| G["gateway :5000<br/>JWT validation + X-User-Id"]
    G -->|/auth/**, /users/**| A["auth-api<br/>Identity + JWT"]
    G -->|/api/bookings …| B["booking-api"]
    G -->|/api/movies …| K["catalog-api"]
    G -->|/api/payments| P["payments-api"]
    G --> AG["aggregator"]
    AG -->|"gRPC + токен Client Credentials"| B & K
    AG -. "/connect/token" .-> IS["identityserver :5010"]
    A --> IDB[("IdentityDb")]
    IS --> ISDB[("IdentityServerDb<br/>окремий SQL Server")]
    PU["pulumi up"] --> KC["keycloak :8080<br/>CinemaRealm"]
```

**Один сервіс — три схеми.** [`PlatformAuthExtensions.AddPlatformAuthentication`](Platform.ServiceDefaults/Security/PlatformAuthExtensions.cs) реєструє `AuthService`, `IdentityServer` і `Keycloak`. Схема-диспетчер `Bearer` за claim `iss` токена пересилає перевірку в потрібну. Мікросервіс НЕ звертається до IdP на кожен запит:
- секрет Auth Service йому відомий;
- ключі IdentityServer і Keycloak завантажуються один раз із discovery document і кешуються.

### Частина 1. ASP.NET Identity + JWT

- **Identity.** `AddIdentity<ApplicationUser, IdentityRole>`:
  - пароль ≥ 8 символів, цифра, великі й малі літери;
  - lockout після 5 невдалих спроб на 15 хв;
  - `RequireConfirmedEmail`.
- **Міграція** [`InitialIdentity`](Services/Auth/Auth.Api/Migrations) створює `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserTokens` … і `RefreshTokens`. Застосовується під час старту.
- **[`JwtTokenService`](Services/Auth/Auth.Api/Services/JwtTokenService.cs).**
  - Access token живе **15 хв** і містить claims `sub`, `unique_name`, `email`, `role[]`, `jti`.
  - Refresh token живе **7 днів**: 64 випадкові байти. У БД зберігається лише SHA-256 (дати створення, закінчення, відкликання, IP).
- **Ротація** ([`RefreshTokenService`](Services/Auth/Auth.Api/Services/RefreshTokenService.cs)): при `/auth/refresh-token` старий токен отримує `RevokedAt` + `ReplacedByTokenHash`, і видається новий. **Повторне використання відкликаного токена** означає викрадення: відкликаються ВСІ активні токени користувача.
- **Де живуть токени:** refresh — у cookie `HttpOnly`, `SameSite=Strict`, `Path=/auth`; access — у тілі відповіді.
- **Ендпоінти** (таблиця 2 методички, [`AuthController`](Services/Auth/Auth.Api/Controllers/AuthController.cs), [`UsersController`](Services/Auth/Auth.Api/Controllers/UsersController.cs)):
  - `register`, `login`, `refresh-token`, `revoke-token`, `logout`;
  - `verify-email`, `resend-verification`, `forgot-password`, `reset-password`, `change-password`;
  - `/users`: Admin — `[Authorize(Roles = "Admin")]`; owner — `sub` з токена = `{id}` або Admin.
- **Одноразові токени** email і скидання пароля:
  - строк дії — 3 год;
  - після підтвердження email і після скидання пароля змінюється security stamp, тож повторне використання дає 400;
  - після скидання і зміни пароля відкликаються всі refresh tokens.
- **Листи:** mock [`DevEmailSender`](Services/Auth/Auth.Api/Services/EmailSender.cs) — лог + `GET /auth/dev/outbox` (лише Development).
- **Ролі** `User` і `Admin` створюються під час старту. Адміністратор `admin@cinema.local` має пароль із параметра `seed-user-password`.
- **Gateway** ([`Program.cs`](Platform.ApiGateway/Program.cs), [`appsettings.json`](Platform.ApiGateway/appsettings.json)):
  - маршрути `/auth/**` (anonymous) і `/users/**` → `auth-api`;
  - на всіх маршрутах API — `AuthorizationPolicy: default`, тож JWT валідується **до** проксіювання, і запит без токена отримує 401 ще в Gateway;
  - `Authorization` передається далі (сервіси валідують незалежно), а YARP transform додає `X-User-Id` з `sub` (підроблений клієнтом заголовок прибирається).
- **Мікросервіси:**
  - `AddPlatformAuthentication` + `[Authorize]` / `[RequirePermission]`;
  - claims у бізнес-логіці — `GET /api/bookings`: звичайний користувач бачить лише **власні** бронювання (глядач з `email` токена), персонал (є `bookings:update`) — будь-якого глядача.

### Частина 2. Duende IdentityServer (OAuth 2.0 / OIDC)

- **Сервер:** `AddIdentityServer().AddAspNetIdentity<ApplicationUser>().AddConfigurationStore(...).AddOperationalStore(...)` на окремому SQL Server ([`Program.cs`](Platform.IdentityServer/Program.cs)).
- **Міграції трьох контекстів** — [`Data/Migrations`](Platform.IdentityServer/Data/Migrations):
  - `PersistedGrantDb` — grants, keys;
  - `ConfigurationDb` — Clients, ApiResources, ApiScopes, IdentityResources;
  - `ApplicationDb` — ASP.NET Identity.

  Конфігурацію з [`Config.cs`](Platform.IdentityServer/Config.cs) [`SeedData`](Platform.IdentityServer/SeedData.cs) переносить у БД.
- **Quickstart UI** (`Pages/`, `wwwroot/`) — з офіційного шаблону `duende-is-aspid`: логін, consent, logout, grants.
- **ApiResources:** `booking_api`, `catalog_api`, `reviews_api`, `payments_api`.
- **ApiScopes** (fine-grained): `bookings.read / .write`, `movies.read / .write`, `reviews.*`, `payments.*`.
- **IdentityResources:** `openid`, `profile`, `email`, `roles`.
- **Clients:**

  | Client | Flow | Деталі |
  |---|---|---|
  | `postman` | Authorization Code | confidential, секрет, PKCE, `offline_access` |
  | `aggregator_service` | Client Credentials | секрет — параметр AppHost `aggregator-client-secret`; scopes `bookings.read movies.read reviews.read` |
  | `swagger` | Authorization Code | **public**, `RequireClientSecret = false`, `RequirePkce = true` |
- **Мікросервіси:** `AddJwtBearer` з `Authority` = IdentityServer і `Audience` = свій ApiResource.
  - Permission ендпоінта покривається scope: `*:read` ← `*.read`, будь-яка зміна ← `*.write` ([`Permissions.OAuthScopeFor`](Platform.ServiceDefaults/Security/Permissions.cs)).
  - gRPC-сервіси мають scope-based політику: `[Authorize(Policy = "bookings.read")]` і т. ін.
- **Aggregator** ([`Program.cs`](Platform.Aggregator/Program.cs)): `Duende.AccessTokenManagement` отримує токен Client Credentials, кешує його й додає `AddClientCredentialsTokenHandler` до кожного gRPC- і HTTP-клієнта.
- **Ліцензія:** Duende IdentityServer 8 безкоштовний у Community Edition (дохід < 1 млн USD). Без ключа він працює в development-режимі; у лозі є попередження.

### Частина 3. Keycloak + Pulumi (Infrastructure as Code)

- **Keycloak — траєкторія Б.** `builder.AddKeycloak("keycloak", 8080).WithDataVolume("cinema-keycloak-data")` (пакет `Aspire.Hosting.Keycloak`, поки preview). Сервіси отримують `WithReference(keycloak)` і `AddKeycloakJwtBearer("keycloak", "CinemaRealm", …)`.
- **[`infra/keycloak`](infra/keycloak)** — Pulumi-проєкт на C# (`Pulumi.Keycloak`):

  | Файл | Що описує |
  |---|---|
  | [`Program.cs`](infra/keycloak/Program.cs) | realm `CinemaRealm` (`RegistrationAllowed`, `ResetPasswordAllowed`, `RememberMe`, теми, access token 15 хв), realm-ролі `admin`, `manager`, `user`, `guest` |
  | [`ResourceServers.cs`](infra/keycloak/ResourceServers.cs) | матриця з таблиць 6–7 |
  | [`ClientFactory.cs`](infra/keycloak/ClientFactory.cs) | фабрика clients: `AuthorizationCode`, `ClientCredentials`, `ResourceServer`; audience mappers винесено в extension-метод `WithAudiences` |

  Resource Server-и `booking-api`, `catalog-api`, `payments-api` створюються так:
  - confidential client з Authorization Services, `ENFORCING`;
  - **scopes** — повний набір з таблиці 6 (orders → bookings, products → movies);
  - **resource**;
  - **role policy** на кожну роль;
  - **scope permission** на кожен scope — ролі, яким він дозволений (таблиця 7; `payments` — лише admin).

  Clients:
  - `cinema.postman` (Authorization Code + PKCE);
  - `cinema.swagger` (public, PKCE);
  - `cinema.aggregator` (Client Credentials + composite-роль `service-reader` з client-level ролей);
  - `cinema.cli` (password grant — лише для автоматичної перевірки матриці).

  Тестові користувачі (email підтверджено, ролі через `UserRoles`, тимчасовий пароль — параметр `temporaryPasswords`): `alice.admin`, `john.manager`, `bob.user`, `gina.guest`.

  Outputs: `RealmUrl`, `TokenEndpoint`, `AdminConsoleUrl`, `ClientIds`, `ClientSecrets` (secret).
- **Permissions у токені.** Користувач обмінює свій access token на **RPT** (`grant_type=urn:ietf:params:oauth:grant-type:uma-ticket`, `audience=booking-api`). Keycloak оцінює Permission Policies і кладе в токен:

  ```json
  "authorization": { "permissions": [ { "rsname": "bookings", "scopes": ["bookings:read", "bookings:update", "bookings:approve"] } ] }
  ```

  Це реальний RPT менеджера з [`lab09-decoded-jwt.json`](docs/screenshots/lab09-decoded-jwt.json).
- **Permission-based авторизація** ([`PermissionAuthorization.cs`](Platform.ServiceDefaults/Security/PermissionAuthorization.cs)):
  - `PermissionRequirement`;
  - `PermissionAuthorizationHandler` читає `authorization.permissions` (Keycloak), `scope` (IdentityServer) або ролі (Auth Service, матриця [`Permissions.RoleMatrix`](Platform.ServiceDefaults/Security/Permissions.cs));
  - атрибут `[RequirePermission("bookings:delete")]`.

  Політика на кожен permission реєструється в `Program.cs` сервісу. Атрибут стоїть на **кожному** ендпоінті Бронювання (bookings, sessions, customers), Каталогу (movies, genres, people) і Payments. Без потрібного permission — **403**, а не 500.

  Відповідність «orders / products» з методички нашим ендпоінтам:

  | Методичка | Наш ендпоінт |
  |---|---|
  | `PUT /orders/{id}` | `POST /api/bookings/{id}/cancel` і `…/pay` (`bookings:update`) |
  | `POST /orders/{id}/approve` | `POST /api/bookings/{id}/check-in` (підтвердити вхід, `bookings:approve`) |
  | `DELETE /orders/{id}` | адміністративне анулювання (`bookings:delete`) |
  | `POST /products/{id}/publish` | `POST /api/movies/{id}/publish` (нове поле `PublishedAt`, міграція `Lab09_MoviePublishedAt`) |

**Розгортання realm:**
```powershell
cd infra\keycloak
pulumi login --local
$env:PULUMI_CONFIG_PASSPHRASE = "<будь-яка фраза для локального стеку>"
$env:KEYCLOAK_PASSWORD = "<Parameters:keycloak-password з: dotnet user-secrets list --project ..\..\Platform.AppHost>"
pulumi stack select dev --create
pulumi preview      # 79 ресурсів: realm, ролі, resource servers, scopes, policies, permissions, clients, users
pulumi up
pulumi stack output
pulumi destroy      # прибрати після демонстрації
```

### Секрети й запуск

Секрети — параметри AppHost: `jwt-secret`, `aggregator-client-secret`, `seed-user-password`, `keycloak-password`, `sql-password`. Aspire генерує їх при першому запуску (`GenerateParameterDefault`, `persist: true`) і зберігає в user-secrets AppHost, тож у репозиторії секретів немає. Подивитися їх можна так: `dotnet user-secrets list --project Platform.AppHost`.

Нові ресурси Dashboard: `auth-api`, `payments-api`, `identityserver`, `identityserver-sql`, `keycloak`.

### Самоперевірка

Повний вивід: [`lab09-verification.log`](docs/screenshots/lab09-verification.log). Скрипт іде через Gateway.

| Перевірка | Результат |
|---|---|
| запит без токена через Gateway | ✅ `GET /api/movies` → **401** |
| реєстрація, login до підтвердження email | ✅ 201, потім login → **403** «Email не підтверджено» |
| підтвердження email одноразове | ✅ `verify-email` → 204, вдруге тим самим токеном → **400** |
| login: access у тілі, refresh у cookie | ✅ 200; cookie `HttpOnly; path=/auth`; claims `sub`, `unique_name`, `email`, `role=User`, строк життя **900 с** |
| refresh rotation і повторне використання | ✅ refresh → 200 з новим cookie; старим токеном → **401** + усі сесії відкликано; історія `/users/{id}/refresh-tokens`: 3 записи, 1 активний |
| скидання пароля одноразове, відкликає сесії | ✅ forgot → 202, reset → 204, тим самим токеном → **400**; refresh після скидання → 401 |
| ролі: User до admin-ендпоінта | ✅ `GET /users` User → **403**, Admin → 200; призначення / зняття ролі Admin → 204 |
| Client Credentials без user context | ✅ токен `aggregator_service`: **немає `sub`**, `scope = bookings.read movies.read reviews.read`, `aud = booking_api catalog_api reviews_api`; `GET /api/movies/1` → 200, `DELETE /api/movies/{id}` → **403** (немає `movies.write`) |
| Aggregator через Client Credentials | ✅ `GET /api/aggregator/movies/1/full` → 200 без попереджень (gRPC до сервісів зі scope-політикою) |
| Authorization Code + PKCE (Postman, alice) | ✅ логін на сторінці Quickstart UI → code → `/connect/token` 200; `GET /api/bookings/1` → 200 |
| public client без PKCE | ✅ `swagger` без `code_challenge` → редірект на сторінку помилки IdentityServer (запит відхилено) |
| `pulumi preview` / `up` | ✅ 79 ресурсів ([вивід](docs/screenshots/lab09-pulumi-preview-up.txt), [знімок realm](docs/screenshots/lab09-keycloak-realm.txt)) |
| manager: PUT /orders → 200, DELETE → 403 | ✅ таблиця нижче: `cancel` (bookings:update) → 404 (доступ є, бронювання 999999 немає), `DELETE` → **403** |
| user до payments | ✅ **403** на всі три ендпоінти |

**Матриця доступів — фактичні коди відповідей** (Keycloak RPT через Gateway; 403 — заборонено permission; 200 / 400 / 404 — permission є, далі звичайна бізнес-валідація: неіснуючий Id 999999 або порожнє тіло):

| Endpoint | Permission | admin | manager | user | guest |
|---|---|---|---|---|---|
| `GET /api/bookings` | `bookings:read` | 200 | 200 | 200 | 403 |
| `POST /api/bookings` | `bookings:create` | 400 | 403 | 400 | 403 |
| `POST /api/bookings/{id}/cancel` (update) | `bookings:update` | 404 | 404 | 403 | 403 |
| `DELETE /api/bookings/{id}` | `bookings:delete` | 404 | 403 | 403 | 403 |
| `POST /api/bookings/{id}/check-in` (approve) | `bookings:approve` | 404 | 404 | 403 | 403 |
| `GET /api/movies` | `movies:read` | 200 | 200 | 200 | 200 |
| `POST /api/movies` | `movies:create` | 400 | 403 | 403 | 403 |
| `PUT /api/movies/{id}` | `movies:update` | 400 | 400 | 403 | 403 |
| `DELETE /api/movies/{id}` | `movies:delete` | 404 | 403 | 403 | 403 |
| `POST /api/movies/{id}/publish` | `movies:publish` | 404 | 404 | 403 | 403 |
| `GET /api/payments` | `payments:read` | 200 | 403 | 403 | 403 |
| `POST /api/payments/process` | `payments:process` | 200 | 403 | 403 | 403 |
| `POST /api/payments/refund` | `payments:refund` | 404 | 403 | 403 | 403 |

Таблиця збігається з таблицями 3.3.1–3.3.3 методички.

**Декодовані JWT** ([`lab09-decoded-jwt.json`](docs/screenshots/lab09-decoded-jwt.json)):
- Auth Service — ролі `User` / `Admin`;
- IdentityServer Client Credentials — без `sub`;
- IdentityServer Authorization Code — `sub`, ролі, scopes;
- Keycloak manager RPT — `authorization.permissions`.

**Postman:** [`docs/postman/Cinema-Lab09.postman_collection.json`](docs/postman/Cinema-Lab09.postman_collection.json). 46 запитів:
- register / verify / login / refresh / revoke / logout / reset / change, `/users`;
- Client Credentials;
- Authorization Code + PKCE (вкладка Authorization → Get New Access Token);
- Keycloak: login → RPT для кожного Resource Server → 13 ендпоінтів матриці.

**Тести** (усього 133): **Auth 20** — нові:
- access 15 хв і claims, зіпсований підпис;
- refresh 7 днів і лише хеш у БД;
- ротація, повторне використання відкликаного токена;
- permissions для Keycloak RPT, IdentityServer scopes, ролей Auth Service;
- вибір схеми за `iss`.

Решта без змін: Booking 20, Catalog 35, Reviews 36, Aggregator 13, EventBus 9.

### Знімки екрана (Лаб. 09)

Ресурси разом з `auth-api`, `identityserver`, `identityserver-sql`, `keycloak`, `payments-api`:

![Ресурси](docs/screenshots/lab09-resources.jpg)

Quickstart UI IdentityServer — сторінка входу Authorization Code Flow:

![Логін IdentityServer](docs/screenshots/lab09-identityserver-login.jpg)

## Лаб. 10 — розгортання в Kubernetes: Aspir8 (aspirate) і ручні маніфести

Платформа з Лаб. 05–09 розгорнута в локальному кластері Docker Desktop (`docker-desktop`, kubeadm, Kubernetes 1.36) двома способами.

| Компонент | Де | Що зроблено |
|---|---|---|
| Aspir8 Deployment | `Platform.AppHost/aspirate-output` | уся платформа з моделі AppHost: 8 Deployment (gateway, aggregator, catalog-api, booking-api, reviews-api, auth-api, payments-api, identityserver) і 6 StatefulSet (sql, identityserver-sql, mongo, redis, messaging, keycloak) з PVC |
| Manual Deployment | `deploy/k8s`, Dockerfile | багатоетапні Dockerfile і власні Deployment + Service для **gateway**, **catalog-api** та **auth-api** (видає JWT), інфраструктура SQL Server / Redis / RabbitMQ |
| Configuration Management | ConfigMap + Secret | відкриті налаштування — ConfigMap; рядки підключення, паролі й ключ підпису JWT (Лаб. 09) — лише Secret, у репозиторії їх немає |
| Networking | Service `ClusterIP` | Gateway звертається до `http://catalog-api` / `http://auth-api`, DNS Kubernetes перетворює ім'я на адресу Service |

### Частина 1. Aspir8

```powershell
dotnet tool install -g aspirate          # aspirate 9.1 зібраний під .NET 9; на машині лише .NET 10 → $env:DOTNET_ROLL_FORWARD = "Major"
kubectl config use-context docker-desktop
docker run -d --name cinema-registry -p 5001:5000 registry:2   # локальний реєстр для образів, які збирає aspirate
cd Platform.AppHost
aspirate init --container-registry localhost:5001 --container-image-tag latest   # → aspirate.json
./aspirate-manifest.ps1                                                       # → manifest.json (див. нижче)
aspirate generate --aspire-manifest manifest.json --image-pull-policy IfNotPresent --output-format kustomize --include-dashboard false
./aspirate-sanitize.ps1
aspirate apply                           # або: kubectl apply -k ./aspirate-output
kubectl get pods,services
kubectl port-forward service/gateway 8080:8080
```

Значення параметрів AppHost (`sql-password`, `jwt-secret`, `redis-password`, ...) aspirate запитує під час `generate` (або `--parameter name=value`) і зберігає зашифрованими паролем у `aspirate-state.json`. Цей файл, як і згенеровані `.*.secrets`, у `.gitignore`.

Що довелося виправити, щоб усі 14 подів були Running:

| Проблема | Рішення |
|---|---|
| aspirate кладе паролі й URI з паролями (`REDIS_PASSWORD`, `MESSAGING_URI`, ключ JWT) у `configMapGenerator.literals` — відкритим текстом у `kustomization.yaml` | `aspirate-sanitize.ps1` переносить такі ключі в `.<ресурс>.param.secrets` (поза git), додає `secretGenerator` і `envFrom.secretRef` у Deployment / StatefulSet |
| Aspire 13 описує пароль в URI-рядках підключення ресурсом `annotated.string` (`{messaging-password-uri-encoded.value}`); aspirate 9.1 його не знає і лишає плейсхолдер у `ConnectionStrings__messaging` → `ACCESS_REFUSED` у RabbitMQ / MongoDB | `aspirate-manifest.ps1` генерує маніфест і підставляє посилання на сам параметр (паролі генеруються без спецсимволів — URI-кодування їх не змінює) |
| endpoint `https` кожного проєкту має той самий `targetPort`, що й `http` → `duplicate containerPort` | sanitize прибирає дублікати портів у Deployment і Service |
| у publish-режимі Keycloak стартує командою `start` (production) і без TLS-сертифіката падає | AppHost у publish-режимі додає `KC_HTTP_ENABLED=true`, `KC_HOSTNAME_STRICT=false` |
| бази Бронювання в кластері немає (у Лаб. 02 її створював скрипт AppHost) | `SchemaMigrator.EnsureDatabaseAsync` створює `CinemaBooking` зі скриптів `db/p1` (вбудовані ресурси Booking.Dal) |

Результат — [`docs/screenshots/lab10-aspirate-cluster.log`](docs/screenshots/lab10-aspirate-cluster.log): усі поди Running, `POST /auth/login` → 200, `GET /api/movies` без токена → 401, з токеном → 200 через Gateway → `http://catalog-api:5024`. Після перевірки — `aspirate destroy`.

### Частина 2. Ручне розгортання

Покрокова інструкція (образи, Secrets, порядок `kubectl apply`, демонстрації) — [`deploy/k8s/README.md`](deploy/k8s/README.md).

* **Dockerfile** (`Services/Catalog/Catalog.Api`, `Platform.ApiGateway`, `Services/Auth/Auth.Api`) — три етапи: `sdk:10.0` → `publish` → `aspnet:10.0`. Спершу копіюються лише `.csproj`, `Directory.Build.props`, `global.json` і виконується `dotnet restore` — цей шар кешується. Фінальний образ працює від `$APP_UID` (не root) і слухає 8080 (catalog-api ще 8081 для gRPC, HTTP/2).
* **Deployment** — `replicas: 2` (gateway, catalog-api), `imagePullPolicy: IfNotPresent`. Проби взято з Лаб. 07:
  * `startupProbe` і `livenessProbe` — `/health/live`, збій → перезапуск контейнера;
  * `readinessProbe` — `/health/ready` (SQL Server, Redis), збій → под виключається з Service.

  Обидва endpoints зареєстровані в усіх середовищах, не лише в Development.
* **Service** — `ClusterIP`, `port 80 → targetPort 8080`; ім'я Service — DNS-ім'я.

### Частина 3. ConfigMap і Secret

* `configmap.yaml`:
  * `gateway-config` — `services__catalog-api__http__0 = http://catalog-api`, `services__auth-api__http__0 = http://auth-api`. Це той самий формат, у якому Aspire передавав адреси для service discovery, тому код Gateway не змінювався;
  * `catalog-config`, `auth-config` — оточення, міграції / seed, issuer і audience JWT.
* Secrets створюються командою `kubectl create secret generic` зі змінних оточення: `catalog-secrets` (`ConnectionStrings__CatalogDb`, Redis, RabbitMQ, ключ JWT), `gateway-secrets` (ключ JWT), `auth-secrets`, `infra-secrets`. Підключення — `envFrom: configMapRef + secretRef`.
* Дані Secret лише закодовані Base64: `kubectl get secret gateway-secrets -o yaml` → значення декодується без жодного ключа. У production — шифрування etcd і Vault / Azure Key Vault.

### Aspir8 vs власні маніфести

| | aspirate-output | deploy/k8s |
|---|---|---|
| Об'єм роботи | усе з AppHost однією командою, 14 ресурсів | кожен ресурс описано вручну |
| Бази, брокер, кеш | StatefulSet + `volumeClaimTemplates` | Deployment; SQL Server — PVC, Redis / RabbitMQ — emptyDir |
| Проби | немає (aspirate не переносить `WithHttpHealthCheck`) | startup / liveness / readiness з Лаб. 07 |
| Ресурси (requests / limits) | немає | задані |
| Порти | порти Kestrel з AppHost (`http://*:5024`), Service на тих самих портах | стандартний 8080, Service 80 → 8080 |
| Секрети | `secretGenerator` з файлів `.*.secrets`, які aspirate розшифровує під час `apply`; паролі параметрів — у ConfigMap (потрібен sanitize) | лише `kubectl create secret`, у YAML нічого секретного |
| Образи | `dotnet publish /t:PublishContainer` → локальний реєстр `localhost:5001` | власні Dockerfile, локальні образи `:v1` |

### Перевірка й демонстрації

[`docs/screenshots/lab10-manual-k8s.log`](docs/screenshots/lab10-manual-k8s.log):
* `kubectl get pods,services` — 2 репліки gateway / catalog-api, Service `ClusterIP`;
* `getent hosts catalog-api` з пода Gateway → `catalog-api.default.svc.cluster.local`;
* через `kubectl port-forward service/gateway 8080:80`: `/auth/login` → JWT, `/api/movies` → 200 (6 фільмів сідінгу);
* `kubectl delete pod` → Deployment одразу створює новий под;
* `kubectl scale deploy/sql --replicas=0` → поди catalog-api лишаються `Running`, але `0/1`, `endpoints` порожні, `RESTARTS` не зростає (readiness, а не liveness); після `--replicas=1` знову Ready;
* `kubectl patch configmap gateway-config` → змінна в контейнері з'являється лише після `kubectl rollout restart deploy/gateway`;
* Secret декодується з Base64 (у звіті значення замасковано).

Маршрут: в інструкції `/api/products`; у домені кінотеатру це `/api/movies` (Лаб. 05, маршрут `catalog-movies`).

### Знімки екрана (Лаб. 10)

Вивід команд з логів вище, відрендерений у зображення.

`kubectl get pods,services,statefulsets` після `aspirate apply`:

![aspirate apply](docs/screenshots/lab10-aspirate-pods-services.jpg)

Gateway → catalog-api через port-forward (Aspir8):

![port-forward Aspir8](docs/screenshots/lab10-aspirate-port-forward.jpg)

Ручне розгортання — `kubectl get pods,services` і проби в `kubectl describe pod`:

![ручне розгортання](docs/screenshots/lab10-manual-pods-services.jpg)

`/api/movies` через port-forward і DNS Kubernetes:

![port-forward ручне](docs/screenshots/lab10-manual-port-forward.jpg)

Відновлення пода та readiness при недоступній базі:

![відновлення і readiness](docs/screenshots/lab10-pod-recovery-readiness.jpg)

ConfigMap + rollout restart, Secret у Base64:

![ConfigMap і Secret](docs/screenshots/lab10-configmap-secret.jpg)
