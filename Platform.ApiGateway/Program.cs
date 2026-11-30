using Platform.ApiGateway.Observability;
using Platform.ServiceDefaults.Correlation;
using Platform.ServiceDefaults.Security;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();   // Serilog, OpenTelemetry, health checks, service discovery

// ---------- YARP: маршрути й кластери — розділ ReverseProxy в appsettings.json ----------
// Адреси кластерів — логічні імена ресурсів AppHost (http://booking-api); реальну адресу підставляє service discovery
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddServiceDiscoveryDestinationResolver()
    // Лаб. 09 (варіант А): після валідації токена Gateway додає X-User-Id з claim sub; підроблений клієнтом заголовок прибирається.
    // Заголовок Authorization YARP передає далі без змін — сервіси валідують JWT НЕЗАЛЕЖНО (варіант Б теж виконується).
    .AddTransforms(context => context.AddRequestTransform(transform =>
    {
        transform.ProxyRequest.Headers.Remove("X-User-Id");
        var user = transform.HttpContext.User;
        if (user.Identity?.IsAuthenticated == true && (user.FindFirst("sub")?.Value ?? user.FindFirst("client_id")?.Value) is { } id)
            transform.ProxyRequest.Headers.TryAddWithoutValidation("X-User-Id", id);
        return ValueTask.CompletedTask;
    }));

// ---------- Лаб. 09: Gateway валідує JWT ПЕРЕД проксіюванням ----------
// Токени трьох IdP (Auth Service, IdentityServer, Keycloak). Gateway — не Resource Server, тому audience не перевіряє:
// лише підпис, issuer і строк дії. Маршрути API мають AuthorizationPolicy "default" (автентифікований користувач) →
// запит без токена отримує 401 ще в Gateway; /auth/** — "anonymous" (login, register, refresh-token).
builder.AddPlatformAuthentication(new PlatformAuthOptions(IdentityServerAudience: null, KeycloakAudience: null));
builder.Services.AddAuthorization();

builder.Services.AddSingleton<GatewayMetrics>();

var app = builder.Build();

// CorrelationId генерується тут, на вході в систему, ДО YARP: далі YARP копіює заголовок у проксований запит
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GatewayLoggingMiddleware>();

app.UseAuthentication();
app.UseAuthorization();
app.MapReverseProxy();
app.MapDefaultEndpoints();

// Довідка: які маршрути обслуговує Gateway
app.MapGet("/", (IProxyConfigProvider config) => Results.Ok(new
{
    gateway = "Cinema «Кадр» API Gateway (YARP)",
    routes = config.GetConfig().Routes
        .OrderBy(r => r.Order ?? 0)
        .Select(r => new { r.RouteId, path = r.Match.Path, r.ClusterId, r.Order }),
    clusters = config.GetConfig().Clusters
        .Select(c => new { c.ClusterId, destinations = c.Destinations?.Values.Select(d => d.Address) })
}));

app.Run();
