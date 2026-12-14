# Build context: repo root (platform/src/Platform.Api references sibling platform/src/Platform.* projects).
FROM mcr.microsoft.com/dotnet/sdk:9.0-noble AS build
WORKDIR /src

COPY platform/src/Platform.Shared/Platform.Shared.csproj platform/src/Platform.Shared/
COPY platform/src/Platform.Domain/Platform.Domain.csproj platform/src/Platform.Domain/
COPY platform/src/Platform.Application/Platform.Application.csproj platform/src/Platform.Application/
COPY platform/src/Platform.Infrastructure/Platform.Infrastructure.csproj platform/src/Platform.Infrastructure/
COPY platform/src/Platform.Api/Platform.Api.csproj platform/src/Platform.Api/
RUN dotnet restore platform/src/Platform.Api/Platform.Api.csproj

COPY platform/src/ platform/src/
RUN dotnet publish platform/src/Platform.Api/Platform.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0-noble AS runtime
WORKDIR /app

RUN apt-get update && apt-get upgrade -y && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
RUN groupadd --system --gid 1001 novapay && useradd --system --uid 1001 --gid 1001 --no-create-home novapay
COPY --from=build /app .
USER novapay

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=5 \
    CMD curl -fsS http://localhost:8080/health/live || exit 1

ENTRYPOINT ["dotnet", "Platform.Api.dll"]
