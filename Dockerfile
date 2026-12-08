FROM node:22-bookworm-slim AS web
WORKDIR /web
COPY frontend/package*.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY src/Dayloom.Core/Dayloom.Core.csproj src/Dayloom.Core/
COPY src/Dayloom.Api/Dayloom.Api.csproj src/Dayloom.Api/
RUN dotnet restore src/Dayloom.Api
COPY src/ src/
RUN dotnet publish src/Dayloom.Api -c Release -o /app --no-restore
COPY --from=web /web/dist /app/wwwroot

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app ./
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Dayloom.Api.dll"]
