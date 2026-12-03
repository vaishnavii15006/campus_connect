FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CampusConnect.Shared/CampusConnect.Shared.csproj src/CampusConnect.Shared/
COPY src/CampusConnect.ApiGateway/CampusConnect.ApiGateway.csproj src/CampusConnect.ApiGateway/
RUN dotnet restore src/CampusConnect.ApiGateway/CampusConnect.ApiGateway.csproj
COPY . .
WORKDIR /src/src/CampusConnect.ApiGateway
RUN dotnet publish CampusConnect.ApiGateway.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CampusConnect.ApiGateway.dll"]
