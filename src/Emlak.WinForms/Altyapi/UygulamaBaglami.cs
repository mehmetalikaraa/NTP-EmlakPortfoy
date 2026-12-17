using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.WinForms.Ai;
using Emlak.WinForms.Core.Ayarlar;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// Uygulama genelinde paylaşılan nesneler (composition root'un ürünü). Modüller ve formlar bunu constructor ile alır;
/// servislere <see cref="Servisler"/> üzerinden, her işte yeni bir ServisKapsami açılarak erişilir.
/// </summary>
public sealed class UygulamaBaglami
{
    public UygulamaBaglami(
        ServisFabrikasi fabrika,
        IKullaniciMesajlari mesajlar,
        AiEntegrasyonu ai,
        UygulamaTercihleri tercihler,
        TercihDeposu tercihDeposu,
        IBaglantiAyarDeposu baglantiDeposu,
        string baglantiOzeti,
        string yuklemeKlasoru)
    {
        Fabrika = fabrika;
        Servisler = new ServisCalistirici(fabrika);
        Mesajlar = mesajlar;
        Ai = ai;
        Tercihler = tercihler;
        TercihDeposu = tercihDeposu;
        BaglantiDeposu = baglantiDeposu;
        BaglantiOzeti = baglantiOzeti;
        // Yerel klasör önbellektir; burada olmayan fotoğraf (başka bilgisayarda yüklenmiş) veritabanından indirilir.
        Depolama = new DosyaDepolama(new DepolamaAyarlari { Yol = yuklemeKlasoru }).VeritabanindanOku(fabrika.Baglanti);
        Fotograflar = new IlanFotografDeposu(Depolama);
    }

    public ServisFabrikasi Fabrika { get; }
    public DosyaDepolama Depolama { get; }
    public IServisCalistirici Servisler { get; }
    public IKullaniciMesajlari Mesajlar { get; }
    public AiEntegrasyonu Ai { get; }
    public IlanFotografDeposu Fotograflar { get; }
    public UygulamaTercihleri Tercihler { get; }
    public TercihDeposu TercihDeposu { get; }
    public IBaglantiAyarDeposu BaglantiDeposu { get; }

    /// <summary>Oturum açmış emlakçı. Kendi ilanlarını ayırt etmek (düzenleme yetkisi, harita rengi) için kullanılır.</summary>
    public Kullanici Emlakci { get; init; } = new();

    /// <summary>İlan oturum açmış emlakçıya mı ait? (Yalnızca sahibi düzenleyip silebilir.)</summary>
    public bool BenimMi(Ilan ilan) => ilan.EmlakciId is { } id && id == Emlakci.Id;

    /// <summary>Durum çubuğunda gösterilen "sunucu / veritabanı" metni (parola içermez).</summary>
    public string BaglantiOzeti { get; }
}
