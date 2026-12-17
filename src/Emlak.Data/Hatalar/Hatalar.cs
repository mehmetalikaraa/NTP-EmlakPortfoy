using System.ComponentModel.DataAnnotations;

namespace Emlak.Data.Hatalar;

/// <summary>İş katmanının tüm özel istisnalarının atası (kalıtım). Mesajlar kullanıcıya gösterilebilir Türkçe metindir.</summary>
public abstract class EmlakHatasi : Exception
{
    protected EmlakHatasi(string mesaj, Exception? ic = null) : base(mesaj, ic) { }
}

/// <summary>Girdi doğrulaması başarısız (boş ad, geçersiz fiyat, tanımsız ev sahibi vb.).</summary>
public class DogrulamaHatasi : EmlakHatasi
{
    /// <summary>Alan adı -> hata mesajları.</summary>
    public IReadOnlyDictionary<string, string[]> Hatalar { get; }

    public DogrulamaHatasi(string mesaj) : base(mesaj) =>
        Hatalar = new Dictionary<string, string[]> { [""] = new[] { mesaj } };

    public DogrulamaHatasi(IDictionary<string, string[]> hatalar)
        : base(string.Join(" ", hatalar.Values.SelectMany(x => x).Distinct()))
        => Hatalar = new Dictionary<string, string[]>(hatalar);
}

/// <summary>İstenen kayıt bulunamadı.</summary>
public class KayitBulunamadiHatasi : EmlakHatasi
{
    public string VarlikAdi { get; }
    public int? Id { get; }
    public KayitBulunamadiHatasi(string varlikAdi, int? id = null) : base($"{varlikAdi} bulunamadı.")
    { VarlikAdi = varlikAdi; Id = id; }
}

/// <summary>Randevu saat çakışması gibi eşzamanlılık/çakışma sorunları.</summary>
public class CakismaHatasi : EmlakHatasi
{
    public CakismaHatasi(string mesaj, Exception? ic = null) : base(mesaj, ic) { }
}

/// <summary>Kaydın mevcut durumunda yapılamayan işlem (ör. reddedilmiş randevuyu onaylamak).</summary>
public class GecersizIslemHatasi : EmlakHatasi
{
    public GecersizIslemHatasi(string mesaj) : base(mesaj) { }
}

/// <summary>Kayıt başka bir emlakçıya ait ya da oturum açılmamış: işlem yapılamaz.</summary>
public class YetkiHatasi : EmlakHatasi
{
    public YetkiHatasi(string mesaj = "Bu kayıt başka bir emlakçıya ait; yalnızca görüntüleyebilirsiniz.") : base(mesaj) { }
}

/// <summary>DataAnnotations tabanlı ortak doğrulayıcı.</summary>
public static class Dogrulayici
{
    public static void Dogrula(object? nesne)
    {
        if (nesne is null) throw new DogrulamaHatasi("Geçersiz istek: veri boş.");
        var sonuc = new List<ValidationResult>();
        if (Validator.TryValidateObject(nesne, new ValidationContext(nesne), sonuc, true)) return;
        var hatalar = new Dictionary<string, string[]>();
        foreach (var s in sonuc)
            hatalar[s.MemberNames.FirstOrDefault() ?? ""] = new[] { s.ErrorMessage ?? "Geçersiz değer." };
        throw new DogrulamaHatasi(hatalar);
    }
}
