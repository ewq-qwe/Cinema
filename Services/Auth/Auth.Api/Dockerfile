# Лаб. 10: багатоетапний образ auth-api (видає JWT, без якого Gateway не пропускає /api/**). Збирати з кореня репозиторію:
#   docker build -t auth-api:v1 -f Services/Auth/Auth.Api/Dockerfile .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["Directory.Build.props", "global.json", "./"]
COPY ["Services/Auth/Auth.Api/Auth.Api.csproj", "Services/Auth/Auth.Api/"]
COPY ["Platform.ServiceDefaults/Platform.ServiceDefaults.csproj", "Platform.ServiceDefaults/"]
RUN dotnet restore "Services/Auth/Auth.Api/Auth.Api.csproj"
COPY ["Services/Auth/Auth.Api/", "Services/Auth/Auth.Api/"]
COPY ["Platform.ServiceDefaults/", "Platform.ServiceDefaults/"]
WORKDIR "/src/Services/Auth/Auth.Api"
RUN dotnet build "Auth.Api.csproj" -c Release -o /app/build --no-restore

FROM build AS publish
RUN dotnet publish "Auth.Api.csproj" -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV Kestrel__Endpoints__http__Url=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Auth.Api.dll"]
