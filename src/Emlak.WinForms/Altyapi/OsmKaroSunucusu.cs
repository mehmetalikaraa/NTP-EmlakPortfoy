using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// Harita karoları için uygulama içi küçük aracı (yalnızca 127.0.0.1'den erişilir).
/// tile.openstreetmap.org, kendini tanıtmayan istemcileri "418 Access blocked" ile engelliyor; DevExpress'in kendi
/// indiricisi bu başlığı güvenilir biçimde göndermediği için harita karoları buradan istenir. Aracı karoyu kendini
/// tanıtan User-Agent ile indirir ve diske yazar (%LOCALAPPDATA%\Emlak\harita-onbellek\osm): aynı bölge tekrar
/// açıldığında internetten indirilmez.
/// </summary>
public static partial class OsmKaroSunucusu
{
    /// <summary>OSM karo kullanım kuralı: uygulama kendini tanıtan bir User-Agent göndermeli.</summary>
    private const string KullaniciAjani = "EmlakPortfoy-Masaustu/1.0 (universite ders projesi; +https://github.com/mehmetalikaraa/NTP-EmlakPortfoy)";

    private static readonly HttpClient Istemci = IstemciOlustur();
    private static readonly string OnbellekKlasoru =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emlak", "harita-onbellek", "osm");
    private static readonly object Kilit = new();
    private static int _port;

    /// <summary>DevExpress OpenStreetMapDataProvider kalıbı (string.Format): {0} alt alan adı, {1} yakınlık düzeyi, {2} x, {3} y.</summary>
    public static string KaroKalibi => $"http://127.0.0.1:{Baslat()}/{{1}}/{{2}}/{{3}}.png";

    [GeneratedRegex(@"^GET /(\d{1,2})/(\d{1,7})/(\d{1,7})\.png ")]
    private static partial Regex IstekDeseni();

    private static HttpClient IstemciOlustur()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd(KullaniciAjani);
        return c;
    }

    private static int Baslat()
    {
        lock (Kilit)
        {
            if (_port != 0) return _port;
            var dinleyici = new TcpListener(IPAddress.Loopback, 0);
            dinleyici.Start();
            _port = ((IPEndPoint)dinleyici.LocalEndpoint).Port;
            _ = Task.Run(() => DinleAsync(dinleyici));
            return _port;
        }
    }

    private static async Task DinleAsync(TcpListener dinleyici)
    {
        while (true)
        {
            TcpClient baglanti;
            try { baglanti = await dinleyici.AcceptTcpClientAsync(); }
            catch (ObjectDisposedException) { return; }
            _ = Task.Run(() => YanitlaAsync(baglanti));
        }
    }

    private static async Task YanitlaAsync(TcpClient baglanti)
    {
        using (baglanti)
        {
            try
            {
                var akis = baglanti.GetStream();
                using var okuyucu = new StreamReader(akis, Encoding.ASCII, false, 1024, leaveOpen: true);
                var ilkSatir = await okuyucu.ReadLineAsync() ?? "";
                while (!string.IsNullOrEmpty(await okuyucu.ReadLineAsync())) { } // başlıkları atla

                byte[]? veri = null;
                var m = IstekDeseni().Match(ilkSatir);
                if (m.Success) veri = await KaroGetirAsync(m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value);

                var baslik = veri is null
                    ? "HTTP/1.1 404 Not Found\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"
                    : $"HTTP/1.1 200 OK\r\nContent-Type: image/png\r\nContent-Length: {veri.Length}\r\nConnection: close\r\n\r\n";
                await akis.WriteAsync(Encoding.ASCII.GetBytes(baslik));
                if (veri is not null) await akis.WriteAsync(veri);
            }
            catch (Exception)
            {
                // Ağ hatası: karo boş kalır, harita ve iğneler yine çalışır.
            }
        }
    }

    private static async Task<byte[]?> KaroGetirAsync(string z, string x, string y)
    {
        var dosya = Path.Combine(OnbellekKlasoru, z, x, y + ".png");
        if (File.Exists(dosya)) return await File.ReadAllBytesAsync(dosya);
        using var yanit = await Istemci.GetAsync($"https://tile.openstreetmap.org/{z}/{x}/{y}.png");
        if (!yanit.IsSuccessStatusCode) return null;
        var veri = await yanit.Content.ReadAsByteArrayAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(dosya)!);
        var gecici = dosya + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllBytesAsync(gecici, veri);
        File.Move(gecici, dosya, overwrite: true);
        return veri;
    }
}
