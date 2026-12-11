# Stage 1: Restore and Publish
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY src/MesPlatform.Simulator/MesPlatform.Simulator.csproj src/MesPlatform.Simulator/
RUN dotnet restore src/MesPlatform.Simulator/MesPlatform.Simulator.csproj

COPY src/MesPlatform.Simulator/ src/MesPlatform.Simulator/
RUN dotnet publish src/MesPlatform.Simulator/MesPlatform.Simulator.csproj \
    -c Release \
    -o /app/publish \
    /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS final
WORKDIR /app

COPY --from=build --chown=$APP_UID:$APP_UID /app/publish .

USER $APP_UID

ENTRYPOINT ["dotnet", "MesPlatform.Simulator.dll"]
