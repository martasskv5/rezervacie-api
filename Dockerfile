FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# Copy published output - handle both direct and nested publish structure
COPY publish/ .
RUN if [ ! -f "rezervacie-api.dll" ]; then \
      if [ -f "s/rezervacie-api.dll" ]; then \
        mv s/* . && rmdir s; \
      else \
        echo "ERROR: rezervacie-api.dll not found in publish output"; \
        find /app -type f -name "*.dll" 2>/dev/null | head -10; \
        exit 1; \
      fi; \
    fi

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/ || exit 1

ENTRYPOINT ["dotnet", "rezervacie-api.dll"]
