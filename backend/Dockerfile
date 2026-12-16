# syntax=docker/dockerfile:1

# ---- build ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first (cached layer as long as project files don't change).
COPY Directory.Build.props Directory.Packages.props Courtside.slnx ./
COPY src/Courtside.Core/Courtside.Core.csproj src/Courtside.Core/
COPY src/Courtside.Data/Courtside.Data.csproj src/Courtside.Data/
COPY src/Courtside.Services/Courtside.Services.csproj src/Courtside.Services/
COPY src/Courtside.Api/Courtside.Api.csproj src/Courtside.Api/
RUN dotnet restore src/Courtside.Api/Courtside.Api.csproj -r linux-x64 -p:PublishReadyToRun=true
COPY src/ src/
# ReadyToRun: methods are precompiled to native code, so a cold start (the free plan sleeps when idle) spends
# less time in the JIT before the first request is answered.
RUN dotnet publish src/Courtside.Api/Courtside.Api.csproj -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true -o /app --no-restore

# ---- runtime ----
# Full aspnet image (not chiseled/extra) because the hall time zone needs tzdata and ICU for he-IL formatting.
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false \
    PORT=8080
COPY --from=build /app .
EXPOSE 8080
# Run as the non-root user that ships with the .NET images.
USER $APP_UID
ENTRYPOINT ["dotnet", "Courtside.Api.dll"]
