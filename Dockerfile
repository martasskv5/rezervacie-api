FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS runtime
WORKDIR /app

# List what we're about to copy
RUN echo "Checking docker build context..." && ls -la /

COPY publish/ .

# Verify the DLL exists
RUN echo "Contents of /app after COPY:" && ls -lah /app && \
    if [ ! -f "/app/rezervacie-api.dll" ]; then \
      echo "ERROR: rezervacie-api.dll not found. Available files:"; \
      find /app -type f -name "*.dll" 2>/dev/null || echo "No DLL files found"; \
      exit 1; \
    else \
      echo "✅ rezervacie-api.dll found"; \
    fi

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD wget -qO- http://127.0.0.1:8080/ || exit 1

ENTRYPOINT ["dotnet", "rezervacie-api.dll"]
