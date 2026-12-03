FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CampusConnect.Shared/CampusConnect.Shared.csproj src/CampusConnect.Shared/
COPY src/Services/CampusConnect.StudentService/CampusConnect.StudentService.csproj src/Services/CampusConnect.StudentService/
RUN dotnet restore src/Services/CampusConnect.StudentService/CampusConnect.StudentService.csproj
COPY . .
WORKDIR /src/src/Services/CampusConnect.StudentService
RUN dotnet publish CampusConnect.StudentService.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CampusConnect.StudentService.dll"]
