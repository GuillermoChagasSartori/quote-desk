FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first: this layer is reused while the packages do not change.
COPY QuoteDesk.Api/QuoteDesk.Api.csproj QuoteDesk.Api/
RUN dotnet restore QuoteDesk.Api
COPY QuoteDesk.Api QuoteDesk.Api
RUN dotnet publish QuoteDesk.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "QuoteDesk.Api.dll"]
