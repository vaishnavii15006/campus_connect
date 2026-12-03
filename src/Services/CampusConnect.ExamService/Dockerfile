FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/CampusConnect.Shared/CampusConnect.Shared.csproj src/CampusConnect.Shared/
COPY src/Services/CampusConnect.ExamService/CampusConnect.ExamService.csproj src/Services/CampusConnect.ExamService/
RUN dotnet restore src/Services/CampusConnect.ExamService/CampusConnect.ExamService.csproj
COPY . .
WORKDIR /src/src/Services/CampusConnect.ExamService
RUN dotnet publish CampusConnect.ExamService.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "CampusConnect.ExamService.dll"]
