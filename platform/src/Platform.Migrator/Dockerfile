# Build context: repo root. Runs migrations then exits (docker-compose's migrator service).
FROM mcr.microsoft.com/dotnet/sdk:9.0-noble AS build
WORKDIR /src

COPY platform/src/Platform.Shared/Platform.Shared.csproj platform/src/Platform.Shared/
COPY platform/src/Platform.Domain/Platform.Domain.csproj platform/src/Platform.Domain/
COPY platform/src/Platform.Application/Platform.Application.csproj platform/src/Platform.Application/
COPY platform/src/Platform.Infrastructure/Platform.Infrastructure.csproj platform/src/Platform.Infrastructure/
COPY platform/src/Platform.Migrator/Platform.Migrator.csproj platform/src/Platform.Migrator/
RUN dotnet restore platform/src/Platform.Migrator/Platform.Migrator.csproj

COPY platform/src/ platform/src/
RUN dotnet publish platform/src/Platform.Migrator/Platform.Migrator.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/runtime:9.0-noble AS runtime
WORKDIR /app

RUN apt-get update && apt-get upgrade -y && rm -rf /var/lib/apt/lists/*
RUN groupadd --system --gid 1001 novapay && useradd --system --uid 1001 --gid 1001 --no-create-home novapay
COPY --from=build /app .
COPY infra/postgres/grants.sql /app/grants.sql
USER novapay

ENTRYPOINT ["dotnet", "Platform.Migrator.dll"]
