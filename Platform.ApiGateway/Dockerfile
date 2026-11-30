# Лаб. 10: багатоетапний образ gateway (YARP). Збирати з КОРЕНЯ репозиторію:
#   docker build -t gateway:v1 -f Platform.ApiGateway/Dockerfile .

# ---------- Етап 1: збірка. Спершу ЛИШЕ .csproj → restore кешується окремим шаром ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Directory.Build.props", "global.json", "./"]
COPY ["Platform.ApiGateway/Platform.ApiGateway.csproj", "Platform.ApiGateway/"]
COPY ["Platform.ServiceDefaults/Platform.ServiceDefaults.csproj", "Platform.ServiceDefaults/"]
RUN dotnet restore "Platform.ApiGateway/Platform.ApiGateway.csproj"
COPY ["Platform.ApiGateway/", "Platform.ApiGateway/"]
COPY ["Platform.ServiceDefaults/", "Platform.ServiceDefaults/"]
WORKDIR "/src/Platform.ApiGateway"
RUN dotnet build "Platform.ApiGateway.csproj" -c Release -o /app/build --no-restore

# ---------- Етап 2: публікація ----------
FROM build AS publish
RUN dotnet publish "Platform.ApiGateway.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Етап 3: фінальний образ ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
# Образ ASP.NET Core слухає 8080 (ASPNETCORE_HTTP_PORTS); адреси сервісів приходять з ConfigMap (services__<ім'я>__http__0)
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Platform.ApiGateway.dll"]
