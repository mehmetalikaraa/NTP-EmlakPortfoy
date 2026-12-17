# Müşteri web sitesi + telefon paneli + API (src/Emlak.Api). Render, Railway, Fly.io gibi Docker destekleyen her yerde çalışır.
# Ayarlar ortam değişkenleriyle verilir: ConnectionStrings__Default (Neon adresi olabilir), Jwt__Key (en az 32 karakter).
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS derleme
WORKDIR /kaynak
COPY db/ db/
COPY src/Emlak.Shared/Emlak.Shared.csproj src/Emlak.Shared/
COPY src/Emlak.Data/Emlak.Data.csproj src/Emlak.Data/
COPY src/Emlak.Api/Emlak.Api.csproj src/Emlak.Api/
RUN dotnet restore src/Emlak.Api/Emlak.Api.csproj
COPY src/Emlak.Shared/ src/Emlak.Shared/
COPY src/Emlak.Data/ src/Emlak.Data/
COPY src/Emlak.Api/ src/Emlak.Api/
RUN dotnet publish src/Emlak.Api/Emlak.Api.csproj -c Release -o /yayin --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /uygulama
COPY --from=derleme /yayin .
# Fotoğraflar veritabanında tutulur; bu klasör yalnızca önbellektir (sunucu yeniden başlayınca silinmesi sorun değil).
ENV Depolama__Yol=/tmp/emlak-foto \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    DOTNET_RUNNING_IN_CONTAINER=true
# Render PORT ortam değişkenini verir (varsayılan 10000); yerelde 8080.
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-8080} exec dotnet Emlak.Api.dll"]
