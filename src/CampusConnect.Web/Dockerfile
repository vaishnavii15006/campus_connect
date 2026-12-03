FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CampusConnect.Shared/CampusConnect.Shared.csproj src/CampusConnect.Shared/
COPY src/CampusConnect.Web/CampusConnect.Web.csproj src/CampusConnect.Web/
RUN dotnet restore src/CampusConnect.Web/CampusConnect.Web.csproj
COPY . .
WORKDIR /src/src/CampusConnect.Web
RUN dotnet publish CampusConnect.Web.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
COPY docs /app/docs
ENTRYPOINT ["dotnet", "CampusConnect.Web.dll"]
