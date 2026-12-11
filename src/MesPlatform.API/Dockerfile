# Stage 1: Restore and Publish
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project files first for optimal Docker layer caching
COPY src/MesPlatform.Domain/MesPlatform.Domain.csproj src/MesPlatform.Domain/
COPY src/MesPlatform.Application/MesPlatform.Application.csproj src/MesPlatform.Application/
COPY src/MesPlatform.Infrastructure/MesPlatform.Infrastructure.csproj src/MesPlatform.Infrastructure/
COPY src/MesPlatform.API/MesPlatform.API.csproj src/MesPlatform.API/

RUN dotnet restore src/MesPlatform.API/MesPlatform.API.csproj

# Copy source code and publish
COPY src/MesPlatform.Domain/ src/MesPlatform.Domain/
COPY src/MesPlatform.Application/ src/MesPlatform.Application/
COPY src/MesPlatform.Infrastructure/ src/MesPlatform.Infrastructure/
COPY src/MesPlatform.API/ src/MesPlatform.API/

RUN dotnet publish src/MesPlatform.API/MesPlatform.API.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Install curl for container healthcheck
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

# Ensure Serilog file sink directory exists and is writable by the non-root app user
RUN mkdir -p /app/logs && chown -R $APP_UID:$APP_UID /app/logs

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

USER $APP_UID

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

HEALTHCHECK --interval=15s --timeout=5s --start-period=20s --retries=5 \
    CMD curl -f http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "MesPlatform.API.dll"]
