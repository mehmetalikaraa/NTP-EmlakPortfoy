using Emlak.Data;
using Emlak.Data.Hatalar;
using Emlak.Data.Models;
using Emlak.Data.Repositories;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Servisler;
using Npgsql;

namespace Emlak.WinForms.Core.Tests;

public class HataCeviriciTestleri
{
    [Fact]
    public void EmlakHatalari_MesajiniKorur()
    {
        Assert.Equal("Başlık gerekli.", HataCevirici.Cevir(new DogrulamaHatasi("Başlık gerekli.")));
        Assert.Equal("Bu saat aralığında başka bir randevu var.", HataCevirici.Cevir(new CakismaHatasi("Bu saat aralığında başka bir randevu var.")));
        Assert.Contains("İlan bulunamadı", HataCevirici.Cevir(new KayitBulunamadiHatasi("İlan", 3)));
        Assert.Equal("Geçersiz", HataCevirici.Cevir(new GecersizIslemHatasi("Geçersiz")));
        Assert.Equal("Oda hatalı", HataCevirici.Cevir(new FormHatasi("Oda hatalı")));
    }

    [Fact]
    public void Dogrulama_BirdenCokAlaniBirlestirir()
    {
        var h = new DogrulamaHatasi(new Dictionary<string, string[]> { ["a"] = new[] { "Ad gerekli." }, ["b"] = new[] { "Fiyat hatalı." } });
        var m = HataCevirici.Cevir(h);
        Assert.Contains("Ad gerekli.", m);
        Assert.Contains("Fiyat hatalı.", m);
    }

    [Fact]
    public void Baglanti_Iptal_Beklenmeyen()
    {
        Assert.Contains("bağlanılamadı", HataCevirici.Cevir(new NpgsqlException("x")));
        Assert.Equal("İşlem iptal edildi.", HataCevirici.Cevir(new TaskCanceledException()));
        Assert.StartsWith("Beklenmeyen", HataCevirici.Cevir(new InvalidOperationException("boom")));
    }
}

public class FotografKurallariTestleri
{
    [Fact]
    public void UzantiBul_MagicBytes()
    {
        Assert.Equal(".jpg", FotografKurallari.UzantiBul(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
        Assert.Equal(".png", FotografKurallari.UzantiBul(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }));
        var webp = "RIFF\0\0\0\0WEBP"u8.ToArray();
        Assert.Equal(".webp", FotografKurallari.UzantiBul(webp));
        Assert.Null(FotografKurallari.UzantiBul("GIF89a......"u8));
        Assert.Null(FotografKurallari.UzantiBul(ReadOnlySpan<byte>.Empty));
    }

    [Fact]
    public void Dogrula_BoyutVeAdet()
    {
        FotografKurallari.Dogrula(1024, 0);
        Assert.Throws<FormHatasi>(() => FotografKurallari.Dogrula(0, 0));
        Assert.Throws<FormHatasi>(() => FotografKurallari.Dogrula(FotografKurallari.MaksBoyut + 1, 0));
        Assert.Throws<FormHatasi>(() => FotografKurallari.Dogrula(10, FotografKurallari.MaksAdet));
    }

    [Fact]
    public void VarsayilanKlasor_OrtamDegiskeniOnceliklidir()
    {
        Assert.Equal("/tmp/yukle", IlanFotografDeposu.VarsayilanKlasor(_ => " /tmp/yukle "));
        Assert.EndsWith(Path.Combine("Emlak", "yuklemeler"), IlanFotografDeposu.VarsayilanKlasor(_ => null));
    }
}

public class ServisCalisticiTestleri
{
    [Fact]
    public async Task Calistir_KapsamUretirVeSonucuDondurur()
    {
        // Veritabanına bağlanmaz: kapsam yalnızca üretilir ve kapatılır.
        var calistirici = new ServisCalistirici(new ServisFabrikasi("Host=yok;Database=x;Username=y"));
        var sonuc = await calistirici.CalistirAsync((k, ct) => Task.FromResult(k.Ilanlar is not null && k.Panel is not null));
        Assert.True(sonuc);
    }

    [Fact]
    public async Task Calistir_HatayiYukariIletir()
    {
        var calistirici = new ServisCalistirici(new ServisFabrikasi("Host=yok;Database=x;Username=y"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            calistirici.CalistirAsync((Func<ServisKapsami, CancellationToken, Task>)((k, ct) => throw new InvalidOperationException())));
    }

    [Fact]
    public void Kurucu_NullReddeder() =>
        Assert.Throws<ArgumentNullException>(() => new ServisCalistirici((ServisFabrikasi)null!));
}

public class IlanYukleyiciTestleri
{
    private sealed class SahteServis : IIlanServisi
    {
        private readonly List<Ilan> _tum;
        public int Cagri;
        public SahteServis(int adet) => _tum = Enumerable.Range(1, adet).Select(i => new Ilan { Id = i }).ToList();

        public Task<SayfaliSonuc<Ilan>> ListeleAsync(IlanFiltre filtre, int sayfa = 1, int sayfaBoyutu = 20, CancellationToken ct = default)
        {
            Cagri++;
            var ogeler = _tum.Skip((sayfa - 1) * sayfaBoyutu).Take(sayfaBoyutu).ToList();
            return Task.FromResult(new SayfaliSonuc<Ilan>(ogeler, _tum.Count, sayfa, sayfaBoyutu));
        }
        public Task<Ilan> GetirAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Ilan> OlusturAsync(IlanKaydetDto dto, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Ilan> GuncelleAsync(int id, IlanKaydetDto dto, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<Ilan> DurumDegistirAsync(int id, IlanDurumu durum, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<string>> SilAsync(int id, bool randevularlaBirlikte = false, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IlanRandevuOzeti> RandevuOzetiAsync(int id, CancellationToken ct = default) => throw new NotSupportedException();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(250, 3)]
    public async Task TumunuGetir_TumSayfalariOkur(int adet, int beklenenCagri)
    {
        var s = new SahteServis(adet);
        var liste = await IlanYukleyici.TumunuGetirAsync(s);
        Assert.Equal(adet, liste.Count);
        Assert.Equal(beklenenCagri, s.Cagri);
        Assert.Equal(adet, liste.Select(i => i.Id).Distinct().Count());
    }
}

public class BaglantiVeTercihTestleri : IDisposable
{
    private readonly string _klasor = Path.Combine(Path.GetTempPath(), "emlak-tercih-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(_klasor)) Directory.Delete(_klasor, true); }

    [Fact]
    public async Task Dene_UlasilamazSunucuTurkceMesajlaBasarisiz()
    {
        var (ok, mesaj) = await VeritabaniBaglantisi.DeneAsync("Host=127.0.0.1;Port=1;Database=x;Username=y;Password=z;Timeout=3");
        Assert.False(ok);
        Assert.False(string.IsNullOrWhiteSpace(mesaj));
    }

    [Fact]
    public void Tercihler_KaydedilipYuklenir()
    {
        var depo = new Emlak.WinForms.Core.Ayarlar.TercihDeposu(Path.Combine(_klasor, "t.json"));
        Assert.Equal("WXI", depo.Yukle().Tema);
        depo.Kaydet(new Emlak.WinForms.Core.Ayarlar.UygulamaTercihleri { GenelUrl = "https://emlak.example/", EmlakciAdi = "Ayşe", Tema = "Office 2019 Colorful" });
        var t = depo.Yukle();
        Assert.Equal("Ayşe", t.EmlakciAdi);
        Assert.Equal("https://emlak.example/i/abc", t.IlanAdresi("abc"));
    }
}
