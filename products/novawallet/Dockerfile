# Build context: repo root.
FROM mcr.microsoft.com/dotnet/sdk:9.0-noble AS build
WORKDIR /src

COPY products/novawallet/src/NovaWallet.Infrastructure/NovaWallet.Infrastructure.csproj products/novawallet/src/NovaWallet.Infrastructure/
COPY products/novawallet/src/NovaWallet.Application/NovaWallet.Application.csproj products/novawallet/src/NovaWallet.Application/
COPY products/novawallet/src/NovaWallet.Api/NovaWallet.Api.csproj products/novawallet/src/NovaWallet.Api/
RUN dotnet restore products/novawallet/src/NovaWallet.Api/NovaWallet.Api.csproj

COPY products/novawallet/src/ products/novawallet/src/
RUN dotnet publish products/novawallet/src/NovaWallet.Api/NovaWallet.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:9.0-noble AS runtime
WORKDIR /app

RUN apt-get update && apt-get upgrade -y && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
RUN groupadd --system --gid 1001 novapay && useradd --system --uid 1001 --gid 1001 --no-create-home novapay
COPY --from=build /app .
USER novapay

ENV ASPNETCORE_URLS=http://+:8081
EXPOSE 8081
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=5 \
    CMD curl -fsS http://localhost:8081/health/live || exit 1

ENTRYPOINT ["dotnet", "NovaWallet.Api.dll"]
