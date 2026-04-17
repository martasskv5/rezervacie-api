# Copy to rezervacie-api/Dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .
RUN set -eu; \
    for attempt in 1 2 3 4 5; do \
      if dotnet restore rezervacie-api.csproj; then \
        exit 0; \
      fi; \
      if [ "$attempt" -eq 5 ]; then \
        echo "dotnet restore failed after ${attempt} attempts"; \
        exit 1; \
      fi; \
      delay=$((attempt * 10)); \
      echo "dotnet restore failed (attempt ${attempt}), retrying in ${delay}s..."; \
      sleep "$delay"; \
    done
RUN dotnet publish rezervacie-api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/ || exit 1

ENTRYPOINT ["dotnet", "rezervacie-api.dll"]
