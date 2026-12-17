# Masaüstü uygulamasını tek bir exe olarak paketler (.NET ve DevExpress içinde; emlakçının bilgisayarına hiçbir şey kurulmaz).
#   1) src\Emlak.WinForms\bulut.example.json dosyasını bulut.json adıyla kopyalayıp Neon bağlantı adresini ve sitenin adresini yazın.
#   2) PowerShell'de repo klasöründe:  .\yayinla.ps1
#   3) yayin\EmlakPortfoy.exe dosyasını emlakçılara gönderin.
# bulut.json yoksa exe yine üretilir, ama açılışta veritabanı bağlantı penceresi gelir.
$ErrorActionPreference = 'Stop'
$kok = $PSScriptRoot
$bulut = Join-Path $kok 'src\Emlak.WinForms\bulut.json'
if (Test-Path $bulut) { Write-Host 'bulut.json bulundu: bulut bağlantısı exe içine gömülecek.' -ForegroundColor Green }
else { Write-Warning 'src\Emlak.WinForms\bulut.json yok: exe açılışta bağlantı soracak.' }

$cikis = Join-Path $kok 'yayin'
dotnet publish (Join-Path $kok 'src\Emlak.WinForms\Emlak.WinForms.csproj') `
    -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true `
    -p:DebugType=None `
    -o $cikis
if ($LASTEXITCODE -ne 0) { throw 'Paketleme başarısız.' }
Move-Item -Force (Join-Path $cikis 'Emlak.WinForms.exe') (Join-Path $cikis 'EmlakPortfoy.exe')
Write-Host "Hazır: $cikis\EmlakPortfoy.exe" -ForegroundColor Green
