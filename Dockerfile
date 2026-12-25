FROM node:22-alpine AS web
WORKDIR /app/web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app
COPY Directory.Build.props ./
COPY src/Reservations.Api/Reservations.Api.csproj src/Reservations.Api/
RUN dotnet restore src/Reservations.Api
COPY src/ src/
COPY --from=web /app/src/Reservations.Api/wwwroot src/Reservations.Api/wwwroot
RUN dotnet publish src/Reservations.Api --no-restore -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /publish ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Reservations.Api.dll"]
