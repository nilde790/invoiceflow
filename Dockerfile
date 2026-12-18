FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia prima i file che determinano le dipendenze, per riusare il restore.
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Invoices.Api/Invoices.Api.csproj src/Invoices.Api/
COPY src/Invoices.Domain/Invoices.Domain.csproj src/Invoices.Domain/
RUN dotnet restore src/Invoices.Api/Invoices.Api.csproj

COPY src/Invoices.Api/ src/Invoices.Api/
COPY src/Invoices.Domain/ src/Invoices.Domain/
RUN dotnet publish src/Invoices.Api/Invoices.Api.csproj --configuration Release \
    --no-restore --output /app/publish -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

COPY --from=build /app/publish/ ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "Invoices.Api.dll"]
