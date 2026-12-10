using Npgsql;

namespace Emlak.WinForms.Core.Ayarlar;

/// <summary>
/// PostgreSQL bağlantı parametreleri (değişmez kayıt). Alanlar yalnızca
/// <see cref="BaglantiDizesiOlustur"/> ile birleşir; böylece özel karakterler doğru kaçırılır.
/// </summary>
public sealed record BaglantiAyarlari
{
    public const int VarsayilanPort = 5432;

    public string Sunucu { get; init; } = "localhost";
    public int Port { get; init; } = VarsayilanPort;
    public string Veritabani { get; init; } = "emlak";
    public string Kullanici { get; init; } = "postgres";
    public string Parola { get; init; } = "";

    /// <summary>Eksik/geçersiz alanların Türkçe açıklamaları; geçerliyse boş liste.</summary>
    public IReadOnlyList<string> Dogrula()
    {
        var hatalar = new List<string>();
        if (string.IsNullOrWhiteSpace(Sunucu)) hatalar.Add("Sunucu adı boş olamaz.");
        if (Port is < 1 or > 65535) hatalar.Add("Port 1 ile 65535 arasında olmalı.");
        if (string.IsNullOrWhiteSpace(Veritabani)) hatalar.Add("Veritabanı adı boş olamaz.");
        if (string.IsNullOrWhiteSpace(Kullanici)) hatalar.Add("Kullanıcı adı boş olamaz.");
        return hatalar;
    }

    public string BaglantiDizesiOlustur()
    {
        var b = new NpgsqlConnectionStringBuilder
        {
            Host = Sunucu.Trim(),
            Port = Port,
            Database = Veritabani.Trim(),
            Username = Kullanici.Trim(),
            Password = Parola,
            Timeout = 8
        };
        return b.ConnectionString;
    }

    /// <summary>Hazır bir bağlantı dizesinden (ör. EMLAK_DB) ayarları çıkarır; ayrıştırılamazsa null.</summary>
    public static BaglantiAyarlari? DizedenOku(string? baglantiDizesi)
    {
        if (string.IsNullOrWhiteSpace(baglantiDizesi)) return null;
        try
        {
            var b = new NpgsqlConnectionStringBuilder(baglantiDizesi);
            return new BaglantiAyarlari
            {
                Sunucu = string.IsNullOrWhiteSpace(b.Host) ? "localhost" : b.Host,
                Port = b.Port,
                Veritabani = b.Database ?? "",
                Kullanici = b.Username ?? "",
                Parola = b.Password ?? ""
            };
        }
        catch (ArgumentException) { return null; }
    }
}
