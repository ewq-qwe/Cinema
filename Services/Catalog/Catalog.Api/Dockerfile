# Лаб. 10: багатоетапний образ catalog-api. Збирати з КОРЕНЯ репозиторію (потрібні Directory.Build.props і спільні Platform.*):
#   docker build -t catalog-api:v1 -f Services/Catalog/Catalog.Api/Dockerfile .
# Образ SDK (~800 МБ) лише компілює; у фінальний образ aspnet (~200 МБ) потрапляє тільки результат dotnet publish.

# ---------- Етап 1: збірка. Спершу ЛИШЕ .csproj → restore кешується окремим шаром ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Directory.Build.props", "global.json", "./"]
COPY ["Services/Catalog/Catalog.Domain/Catalog.Domain.csproj", "Services/Catalog/Catalog.Domain/"]
COPY ["Services/Catalog/Catalog.Dal/Catalog.Dal.csproj", "Services/Catalog/Catalog.Dal/"]
COPY ["Services/Catalog/Catalog.Bll/Catalog.Bll.csproj", "Services/Catalog/Catalog.Bll/"]
COPY ["Services/Catalog/Catalog.Api/Catalog.Api.csproj", "Services/Catalog/Catalog.Api/"]
COPY ["Platform.ServiceDefaults/Platform.ServiceDefaults.csproj", "Platform.ServiceDefaults/"]
COPY ["Platform.EventBus/Platform.EventBus.csproj", "Platform.EventBus/"]
RUN dotnet restore "Services/Catalog/Catalog.Api/Catalog.Api.csproj"
# Код змінюється частіше за залежності: цей шар перебудовується, а restore вище береться з кешу
COPY ["Services/Catalog/", "Services/Catalog/"]
COPY ["Platform.ServiceDefaults/", "Platform.ServiceDefaults/"]
COPY ["Platform.EventBus/", "Platform.EventBus/"]
WORKDIR "/src/Services/Catalog/Catalog.Api"
RUN dotnet build "Catalog.Api.csproj" -c Release -o /app/build --no-restore

# ---------- Етап 2: публікація ----------
FROM build AS publish
RUN dotnet publish "Catalog.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Етап 3: фінальний образ — лише runtime ASP.NET Core ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
# appsettings.json задає Kestrel-endpoint-и на localhost (для Aspire); у контейнері слухаємо всі інтерфейси:
# 8080 — HTTP/1.1 (REST, health checks для проб Kubernetes), 8081 — HTTP/2 h2c (gRPC для Aggregator)
ENV Kestrel__Endpoints__http__Url=http://+:8080 \
    Kestrel__Endpoints__grpc__Url=http://+:8081 \
    Kestrel__Endpoints__grpc__Protocols=Http2
EXPOSE 8080 8081
USER $APP_UID
ENTRYPOINT ["dotnet", "Catalog.Api.dll"]
