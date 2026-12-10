namespace Emlak.Data.YapayZeka;

public static class YapayZekaFabrikasi
{
    public static readonly TimeSpan Zamanasimi = TimeSpan.FromSeconds(30);

    /// <summary>Ayarlara göre servis üretir; anahtar yoksa Etkin=false servis döner.</summary>
    public static IYapayZekaServisi Olustur(YapayZekaAyarlari? ayarlar = null, HttpClient? http = null)
    {
        ayarlar ??= YapayZekaAyarlari.OrtamdanOku();
        if (!ayarlar.AnahtarVar) return new YapayZekaServisi(null, ayarlar.Saglayici);
        http ??= new HttpClient();
        http.Timeout = Zamanasimi;
        IMetinUretici uretici = ayarlar.Saglayici == "claude"
            ? new ClaudeMetinUretici(http, ayarlar.ApiAnahtari!, ayarlar.Model)
            : new GeminiMetinUretici(http, ayarlar.ApiAnahtari!, ayarlar.Model);
        return new YapayZekaServisi(uretici, ayarlar.Saglayici);
    }
}
