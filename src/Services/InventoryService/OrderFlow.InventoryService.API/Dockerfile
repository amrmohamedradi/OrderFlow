# Stage 1: Build
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so the restore layer is cached until one of them changes
COPY BuildingBlocks/OrderFlow.BuildingBlocks.Messaging/OrderFlow.BuildingBlocks.Messaging.csproj BuildingBlocks/OrderFlow.BuildingBlocks.Messaging/
COPY src/BuildingBlocks/OrderFlow.BuildingBlocks.Contracts/OrderFlow.BuildingBlocks.Contracts.csproj src/BuildingBlocks/OrderFlow.BuildingBlocks.Contracts/
COPY src/BuildingBlocks/OrderFlow.BuildingBlocks.Observability/OrderFlow.BuildingBlocks.Observability.csproj src/BuildingBlocks/OrderFlow.BuildingBlocks.Observability/
COPY src/Services/InventoryService/OrderFlow.InventoryService.API/OrderFlow.InventoryService.API.csproj src/Services/InventoryService/OrderFlow.InventoryService.API/
RUN dotnet restore src/Services/InventoryService/OrderFlow.InventoryService.API

COPY . .
RUN dotnet publish src/Services/InventoryService/OrderFlow.InventoryService.API -c Release -o /app/publish

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

USER $APP_UID
EXPOSE 8080

ENTRYPOINT ["dotnet", "OrderFlow.InventoryService.API.dll"]
