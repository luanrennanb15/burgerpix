# ---------- Build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restaura os pacotes primeiro (camada fica em cache enquanto o .csproj não mudar).
COPY src/BurgerPix.Api/BurgerPix.Api.csproj src/BurgerPix.Api/
RUN dotnet restore src/BurgerPix.Api/BurgerPix.Api.csproj

COPY src/ src/
RUN dotnet publish src/BurgerPix.Api/BurgerPix.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

COPY --from=build /app/publish .

# Roda sem privilégio de root (usuário "app" já existe na imagem oficial).
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "BurgerPix.Api.dll"]
