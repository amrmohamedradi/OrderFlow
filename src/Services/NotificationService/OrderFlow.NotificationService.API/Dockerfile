# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY . .

WORKDIR /src/src/Services/NotificationService/OrderFlow.NotificationService.API

RUN dotnet restore
RUN dotnet publish -c Release -o /app/publish

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

WORKDIR /app

COPY --from=build /app/publish .

# Serilog writes to ./logs, so the non-root user needs to own it
RUN mkdir -p logs && chown $APP_UID logs
USER $APP_UID

EXPOSE 8080

ENTRYPOINT ["dotnet", "OrderFlow.NotificationService.API.dll"]