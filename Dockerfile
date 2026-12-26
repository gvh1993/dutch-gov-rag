# The API and the web application, for compose.yaml.
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /source
COPY . .
RUN dotnet publish src/DutchGovRag.Api --output /publish/api \
 && dotnet publish src/DutchGovRag.Web --output /publish/web

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS api
WORKDIR /app
COPY --from=build /publish/api .
USER $APP_UID
ENTRYPOINT ["dotnet", "DutchGovRag.Api.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS web
WORKDIR /app
COPY --from=build /publish/web .
USER $APP_UID
ENTRYPOINT ["dotnet", "DutchGovRag.Web.dll"]
