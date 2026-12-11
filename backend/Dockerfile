# Produkcinis API atvaizdas. Kūrimas iš repozitorijos šaknies:
#   docker build -f backend/Dockerfile -t saskaitu-agentas-api backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY SaskaituAgentas.slnx dotnet-tools.json ./
COPY src/SaskaituAgentas.Api/SaskaituAgentas.Api.csproj src/SaskaituAgentas.Api/
RUN dotnet restore src/SaskaituAgentas.Api/SaskaituAgentas.Api.csproj
COPY src/ src/
RUN dotnet publish src/SaskaituAgentas.Api/SaskaituAgentas.Api.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_gcServer=0 \
    Logging__Format=json \
    Documents__StoragePath=/data/documents \
    DataProtection__KeysPath=/data/keys
COPY --from=build /app .
# Neprivilegijuotas vartotojas (app, UID 1654 – iš bazinio atvaizdo); /data – nuolatinis tomas dokumentams ir raktams.
RUN mkdir -p /data/documents /data/keys && chown -R app:app /data && chmod 700 /data/documents /data/keys
USER app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD ["dotnet", "SaskaituAgentas.Api.dll", "healthcheck"]
ENTRYPOINT ["dotnet", "SaskaituAgentas.Api.dll"]
