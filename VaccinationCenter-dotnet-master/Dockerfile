# Stage 1 : Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY VaccinationCenter.csproj ./
RUN dotnet restore

COPY . .
RUN dotnet publish VaccinationCenter.csproj -c Release -o /app/publish
# ↑ Supprime --no-restore

# Stage 2 : Runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN mkdir -p /app/data
COPY --from=build /app/publish .

ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/vaccination.db"
ENV ASPNETCORE_URLS="http://+:8080"
ENV ASPNETCORE_ENVIRONMENT="Production"

EXPOSE 8080
ENTRYPOINT ["dotnet", "VaccinationCenter.dll"]