using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Platform.ServiceDefaults.Correlation;
using Platform.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// ---------- Лаб. 09: JWT від трьох Identity Provider-ів (Auth Service / IdentityServer / Keycloak) ----------
// audience: ApiResource IdentityServer "payments_api", Resource Server Keycloak "payments-api"
builder.AddPlatformAuthentication(new PlatformAuthOptions(IdentityServerAudience: "payments_api", KeycloakAudience: "payments-api"));

// ---------- Permission-based авторизація: політика на кожен permission з таблиці 10 ----------
builder.Services.AddAuthorization(options =>
{
    foreach (var permission in Permissions.Payments.All)
        options.AddPolicy(permission, policy => policy.Requirements.Add(new PermissionRequirement(permission)));
});
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();

builder.Services.AddProblemDetails();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new() { Title = "Cinema Payments API (demo)", Version = "v1.0", Description = "Лаб. 09: permission-based авторизація, доступ лише admin" });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    o.AddSecurityRequirement(doc => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", doc)] = [] });
});

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapDefaultEndpoints();
app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();

app.Run();

public partial class Program;
