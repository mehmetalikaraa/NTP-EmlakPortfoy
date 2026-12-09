using System.Net;
using System.Text.Json;
using Emlak.Desktop.Core;
using Emlak.Desktop.Core.ViewModels;
using Emlak.Shared;

namespace Emlak.Desktop.Tests;

public class IlanlarTestleri
{
    private static Ortam Hazirla()
    {
        var o = new Ortam();
        o.Handler.Json(HttpMethod.Get, "/api/ev-sahipleri", new List<EvSahibiDto> { new() { Id = 3, AdSoyad = "Veli Kaya" } });
        o.Handler.Json(HttpMethod.Get, "/api/ilanlar?", Ortam.Sayfa(Ortam.Ilan(1), Ortam.Ilan(2, "Villa", 9_000_000)));
        return o;
    }

    [Fact]
    public async Task Yukleme_listeyi_ve_ev_sahiplerini_doldurur()
    {
        using var o = Hazirla();
        var vm = new IlanlarViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.Equal(2, vm.Ilanlar.Count);
        Assert.Equal("2.500.000 ₺", vm.Ilanlar[0].Fiyat);
        Assert.Equal(2, vm.EvSahipleri.Count); // (Yok) + Veli
        Assert.Equal("2 ilan", vm.ToplamMetni);
    }

    [Fact]
    public async Task Filtreler_istege_yansir()
    {
        using var o = Hazirla();
        var vm = new IlanlarViewModel(o.Baglam);
        vm.FiltreDurum = vm.DurumFiltreleri.First(d => d.Deger == IlanDurumu.Pasif);
        vm.FiltreTur = vm.TurFiltreleri.First(d => d.Deger == IlanTuru.Kiralik);
        vm.FiltreMinFiyat = "1.000,50";
        await vm.AraCommand.CalistirAsync();
        var yol = o.Handler.Istekler.Last(i => i.YolVeSorgu.StartsWith("/api/ilanlar")).YolVeSorgu;
        Assert.Contains("durum=pasif", yol);
        Assert.Contains("tur=kiralik", yol);
        Assert.Contains("minFiyat=1000.50", yol.Replace("1000.5&", "1000.50&"));
    }

    [Fact]
    public async Task Gecersiz_formda_API_cagrilmaz_ve_hata_gosterilir()
    {
        using var o = Hazirla();
        var vm = new IlanlarViewModel(o.Baglam);
        vm.Form.Baslik = "Başlık"; vm.Form.Il = "İzmir"; vm.Form.Ilce = "Bornova"; vm.Form.Fiyat = "abc";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Single(o.Ui.Hatalar);
        Assert.Contains("Fiyat", o.Ui.Hatalar[0]);
        Assert.DoesNotContain(o.Handler.Istekler, i => i.Yontem == HttpMethod.Post);
    }

    [Fact]
    public async Task Yeni_ilan_kaydedilir_ve_uyan_musteriler_gosterilir()
    {
        using var o = Hazirla();
        var yeni = Ortam.Ilan(10, "Yeni daire", 1_250_000);
        o.Handler.Json(HttpMethod.Post, "/api/ilanlar", yeni, HttpStatusCode.Created);
        o.Handler.Json(HttpMethod.Get, "/api/ilanlar/10/eslesen-musteriler", new List<EslesenMusteriDto>
        {
            new(new MusteriDto { Id = 1, AdSoyad = "Ali Veli", Telefon = "555" }, 92),
            new(new MusteriDto { Id = 2, AdSoyad = "Ayşe Kaya" }, 61)
        });
        var vm = new IlanlarViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Form.Baslik = "Yeni daire"; vm.Form.Fiyat = "1.250.000"; vm.Form.Il = "İzmir"; vm.Form.Ilce = "Bornova"; vm.Form.OdaSayisi = "2+1";
        vm.Form.Tur = IlanTuru.Kiralik; vm.Form.EvSahibiId = 3;

        await vm.KaydetCommand.CalistirAsync();

        var post = o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Post && i.YolVeSorgu == "/api/ilanlar");
        using var doc = JsonDocument.Parse(post.Govde!);
        Assert.Equal(1250000m, doc.RootElement.GetProperty("fiyat").GetDecimal());
        Assert.Equal("kiralik", doc.RootElement.GetProperty("tur").GetString());
        Assert.Equal(3, doc.RootElement.GetProperty("evSahibiId").GetInt32());
        Assert.Equal("2+1", doc.RootElement.GetProperty("odaSayisi").GetString());
        Assert.NotNull(o.Ui.GosterilenEslesme);
        Assert.Equal(2, o.Ui.GosterilenEslesme!.Musteriler.Count);
        Assert.Equal("%92", o.Ui.GosterilenEslesme.Musteriler[0].Uyum);
    }

    [Fact]
    public async Task Uyan_musteri_yoksa_pencere_acilmaz()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Post, "/api/ilanlar", Ortam.Ilan(11), HttpStatusCode.Created);
        o.Handler.Json(HttpMethod.Get, "/api/ilanlar/11/eslesen-musteriler", new List<EslesenMusteriDto>());
        var vm = new IlanlarViewModel(o.Baglam);
        vm.Form.Baslik = "x"; vm.Form.Fiyat = "100"; vm.Form.Il = "a"; vm.Form.Ilce = "b";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Null(o.Ui.GosterilenEslesme);
    }

    [Fact]
    public async Task Mevcut_ilan_guncellenir_durum_degisir_ve_link_kopyalanir()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Put, "/api/ilanlar/1", Ortam.Ilan(1));
        o.Handler.Json(HttpMethod.Patch, "/api/ilanlar/1/durum", Ortam.Ilan(1, durum: IlanDurumu.Satildi));
        var vm = new IlanlarViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Secili = vm.Ilanlar[0];
        Assert.Equal("Deniz manzaralı daire", vm.Form.Baslik);
        Assert.Equal("2500000", vm.Form.Fiyat);

        await vm.KaydetCommand.CalistirAsync();
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Put && i.YolVeSorgu == "/api/ilanlar/1");

        vm.YeniDurum = vm.DurumSecenekleri.First(d => d.Deger == IlanDurumu.Satildi);
        await vm.DurumDegistirCommand.CalistirAsync();
        var patch = o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Patch);
        Assert.Contains("\"durum\":\"satildi\"", patch.Govde);

        vm.LinkKopyalaCommand.Execute(null);
        Assert.Equal("http://sunucu:5000/i/abc123", o.Ui.Pano);
    }

    [Fact]
    public async Task Silme_onay_olmadan_yapilmaz()
    {
        using var o = Hazirla();
        o.Handler.Yanit(HttpMethod.Delete, "/api/ilanlar/1", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var vm = new IlanlarViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Secili = vm.Ilanlar[0];
        o.Ui.OnayCevabi = false;
        await vm.SilCommand.CalistirAsync();
        Assert.DoesNotContain(o.Handler.Istekler, i => i.Yontem == HttpMethod.Delete);
        o.Ui.OnayCevabi = true;
        await vm.SilCommand.CalistirAsync();
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Delete && i.YolVeSorgu == "/api/ilanlar/1");
    }

    [Fact]
    public async Task Fotograf_multipart_olarak_yuklenir()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Post, "/api/ilanlar/1/fotograf", new FotografDto(5, "/foto/1/a.jpg", 0), HttpStatusCode.Created);
        o.Dosya.Dosyalar[@"C:\foto\salon.jpg"] = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 };
        o.Ui.SecilecekFotograflar.Add(@"C:\foto\salon.jpg");
        var vm = new IlanlarViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Secili = vm.Ilanlar[0];
        await vm.FotografYukleCommand.CalistirAsync();
        var i = o.Handler.Istekler.Single(x => x.YolVeSorgu == "/api/ilanlar/1/fotograf");
        Assert.Equal("multipart/form-data", i.IcerikTuru);
        Assert.Contains("name=dosya", i.Govde);
        Assert.Contains("filename=salon.jpg;", i.Govde);
    }

    [Fact]
    public async Task Sunucu_hatasi_iletisim_kutusuyla_gosterilir()
    {
        using var o = Hazirla();
        o.Handler.Problem(HttpMethod.Post, "/api/ilanlar", HttpStatusCode.BadRequest, "Ev sahibi bulunamadı.");
        var vm = new IlanlarViewModel(o.Baglam);
        vm.Form.Baslik = "x"; vm.Form.Fiyat = "100"; vm.Form.Il = "a"; vm.Form.Ilce = "b";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Equal(new[] { "Ev sahibi bulunamadı." }, o.Ui.Hatalar);
        Assert.True(vm.Bosta);
    }
}

public class MusterilerTestleri
{
    private static Ortam Hazirla()
    {
        var o = new Ortam();
        o.Handler.Json(HttpMethod.Get, "/api/musteriler", new List<MusteriDto>
        {
            new() { Id = 1, AdSoyad = "Ali Veli", ArananTur = IlanTuru.Satilik, MinFiyat = 1_000_000, MaxFiyat = 3_000_000, ArananIl = "İzmir" }
        });
        o.Handler.Json(HttpMethod.Get, "/api/musteriler/1/eslesen-ilanlar", new List<EslesenIlanDto>
        {
            new(Ortam.Ilan(1), 95), new(Ortam.Ilan(2, "Villa"), 70), new(Ortam.Ilan(3, "Arsa"), 55)
        });
        return o;
    }

    private static async Task<MusterilerViewModel> Eslesmis(Ortam o)
    {
        var vm = new MusterilerViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Secili = vm.Musteriler[0];
        await vm.EslesenleriBulCommand.CalistirAsync();
        return vm;
    }

    [Fact]
    public async Task Secilen_musterinin_kriterleri_forma_ve_eslesenler_listeye_gelir()
    {
        using var o = Hazirla();
        var vm = await Eslesmis(o);
        Assert.Equal("Satılık", vm.Form.ArananTur.Etiket);
        Assert.Equal("1000000", vm.Form.MinFiyat);
        Assert.Equal(3, vm.Eslesenler.Count);
        Assert.Equal("%95", vm.Eslesenler[0].Uyum);
        Assert.Contains("Satılık", vm.Musteriler[0].Aranan);
    }

    [Fact]
    public async Task Portfoy_isaretlenen_ilanlarla_olusturulur_kaydedilir_ve_acilir()
    {
        using var o = Hazirla();
        var pdf = new byte[] { 1, 2, 3 };
        o.Handler.Yanit(HttpMethod.Post, "/api/portfoyler", _ =>
        { var y = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(pdf) }; y.Content.Headers.ContentType = new("application/pdf"); return y; });
        o.Ui.KaydetYolu = @"C:\Belgeler\portfoy.pdf";
        var vm = await Eslesmis(o);
        Assert.False(vm.PortfoyOlusturCommand.CanExecute(null)); // hiçbiri işaretli değil
        vm.Eslesenler[0].Secili = true; vm.Eslesenler[2].Secili = true;
        Assert.True(vm.PortfoyOlusturCommand.CanExecute(null));
        Assert.Equal(2, vm.SeciliEslesenSayisi);

        await vm.PortfoyOlusturCommand.CalistirAsync();

        var istek = o.Handler.Istekler.Single(i => i.YolVeSorgu == "/api/portfoyler");
        Assert.Contains("\"musteriId\":1", istek.Govde);
        Assert.Contains("\"ilanIdleri\":[1,3]", istek.Govde);
        Assert.Equal(pdf, o.Dosya.Dosyalar[@"C:\Belgeler\portfoy.pdf"]);
        Assert.Equal(new[] { @"C:\Belgeler\portfoy.pdf" }, o.Ui.Acilanlar);
        Assert.StartsWith("portfoy-Ali-Veli-", o.Ui.KaydetOnerileri[0]);
        Assert.EndsWith(".pdf", o.Ui.KaydetOnerileri[0]);
    }

    [Fact]
    public async Task Kaydet_iletisim_kutusu_iptal_edilirse_sunucuya_istek_gitmez()
    {
        using var o = Hazirla();
        o.Ui.KaydetYolu = null;
        var vm = await Eslesmis(o);
        vm.Eslesenler[0].Secili = true;
        await vm.PortfoyOlusturCommand.CalistirAsync();
        Assert.DoesNotContain(o.Handler.Istekler, i => i.YolVeSorgu == "/api/portfoyler");
        Assert.Empty(o.Ui.Acilanlar);
    }

    [Fact]
    public async Task Dosya_yazilamazsa_hata_gosterilir_ve_dosya_acilmaz()
    {
        using var o = Hazirla();
        o.Handler.Yanit(HttpMethod.Post, "/api/portfoyler", _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[] { 1 }) });
        var vm = new MusterilerViewModel(new Emlak.Desktop.Core.Services.Baglam(o.Api, o.Ui, new YazamayanDosya(), o.Baglam.AyarDeposu));
        await vm.YukleAsync(); vm.Secili = vm.Musteriler[0]; await vm.EslesenleriBulCommand.CalistirAsync();
        vm.Eslesenler[0].Secili = true; o.Ui.KaydetYolu = @"Z:\yok.pdf";
        await vm.PortfoyOlusturCommand.CalistirAsync();
        Assert.Single(o.Ui.Hatalar);
        Assert.Empty(o.Ui.Acilanlar);
    }

    private class YazamayanDosya : Emlak.Desktop.Core.Services.IDosyaServisi
    {
        public byte[] OkuBayt(string yol) => throw new IOException();
        public void YazBayt(string yol, byte[] icerik) => throw new IOException("disk dolu");
    }

    [Fact]
    public async Task Kriterli_musteri_kaydedilir_ve_tutarsiz_aralik_reddedilir()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Post, "/api/musteriler", new MusteriDto { Id = 9, AdSoyad = "Yeni" }, HttpStatusCode.Created);
        var vm = new MusterilerViewModel(o.Baglam);
        vm.Form.AdSoyad = "Yeni Müşteri"; vm.Form.MinFiyat = "2.000.000"; vm.Form.MaxFiyat = "1.000.000";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Single(o.Ui.Hatalar);
        Assert.DoesNotContain(o.Handler.Istekler, i => i.Yontem == HttpMethod.Post);

        vm.Form.MaxFiyat = "3.000.000"; vm.Form.MinOda = "3"; vm.Form.ArananTur = vm.TurSecenekleri.First(t => t.Deger == IlanTuru.Kiralik);
        await vm.KaydetCommand.CalistirAsync();
        var post = o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Post);
        using var d = JsonDocument.Parse(post.Govde!);
        Assert.Equal(2000000m, d.RootElement.GetProperty("minFiyat").GetDecimal());
        Assert.Equal(3, d.RootElement.GetProperty("minOda").GetInt32());
        Assert.Equal("kiralik", d.RootElement.GetProperty("arananTur").GetString());
        Assert.Equal(JsonValueKind.Null, d.RootElement.GetProperty("maxOda").ValueKind);
    }
}

public class RandevularTestleri
{
    private static RandevuDto R(int id, RandevuDurumu d) =>
        new(id, 1, "Daire", null, "Mehmet", "0555", new DateTime(2026, 12, 10, 7, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 10, 7, 30, 0, DateTimeKind.Utc), d, null, DateTime.UtcNow);

    private static Ortam Hazirla()
    {
        var o = new Ortam();
        o.Handler.Json(HttpMethod.Get, "/api/ilanlar?", Ortam.Sayfa(Ortam.Ilan(1)));
        o.Handler.Json(HttpMethod.Get, "/api/musteriler", new List<MusteriDto> { new() { Id = 4, AdSoyad = "Ali" } });
        o.Handler.Json(HttpMethod.Get, "/api/randevular", new List<RandevuDto> { R(1, RandevuDurumu.Bekliyor), R(2, RandevuDurumu.Onaylandi) });
        return o;
    }

    [Fact]
    public async Task Varsayilan_filtre_bekleyenler_ve_saatler_Turkiye_saatiyle_gosterilir()
    {
        using var o = Hazirla();
        var vm = new RandevularViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.Contains("durum=bekliyor", o.Handler.Istekler.Last(i => i.YolVeSorgu.StartsWith("/api/randevular")).YolVeSorgu);
        Assert.Equal("10.12.2026 10:00", vm.Randevular[0].Zaman); // 07:00 UTC = 10:00 TRT
        Assert.Equal("10:00–10:30", vm.Randevular[0].Saat);
    }

    [Fact]
    public async Task Tarih_filtresi_yyyy_MM_dd_olarak_gider()
    {
        using var o = Hazirla();
        var vm = new RandevularViewModel(o.Baglam) { FiltreTarih = new DateTime(2026, 12, 10, 15, 30, 0) };
        await vm.ListeleAsync();
        Assert.Contains("tarih=2026-12-10", o.Handler.Istekler.Last().YolVeSorgu);
    }

    [Fact]
    public async Task Bekleyen_onaylanir_reddedilir_ve_digerleri_icin_komut_kapali_olur()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Patch, "/api/randevular/1/onayla", R(1, RandevuDurumu.Onaylandi));
        o.Handler.Json(HttpMethod.Patch, "/api/randevular/1/reddet", R(1, RandevuDurumu.Reddedildi));
        var vm = new RandevularViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.False(vm.OnaylaCommand.CanExecute(null));
        vm.Secili = vm.Randevular[1]; // onaylı
        Assert.False(vm.OnaylaCommand.CanExecute(null));
        vm.Secili = vm.Randevular[0];
        Assert.True(vm.OnaylaCommand.CanExecute(null));
        await vm.OnaylaCommand.CalistirAsync();
        await vm.ReddetCommand.CalistirAsync();
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Patch && i.YolVeSorgu == "/api/randevular/1/onayla");
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Patch && i.YolVeSorgu == "/api/randevular/1/reddet");
    }

    [Fact]
    public async Task Cakisma_409_mesaji_kullaniciya_gosterilir()
    {
        using var o = Hazirla();
        o.Handler.Problem(HttpMethod.Patch, "/api/randevular/1/onayla", HttpStatusCode.Conflict, "Bu saatte başka bir randevu var.");
        var vm = new RandevularViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.Secili = vm.Randevular[0];
        await vm.OnaylaCommand.CalistirAsync();
        Assert.Equal(new[] { "Bu saatte başka bir randevu var." }, o.Ui.Hatalar);
    }

    [Fact]
    public async Task Elle_eklenen_randevu_Turkiye_saatinden_UTCye_cevrilir()
    {
        using var o = Hazirla();
        o.Handler.Json(HttpMethod.Post, "/api/randevular", R(5, RandevuDurumu.Onaylandi), HttpStatusCode.Created);
        var vm = new RandevularViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.YeniIlan = vm.Ilanlar[0]; vm.YeniMusteri = vm.Musteriler[0];
        vm.YeniAd = "Zeynep"; vm.YeniTelefon = "0532"; vm.YeniTarih = new DateTime(2026, 12, 15); vm.YeniSaat = "14:30";
        await vm.EkleCommand.CalistirAsync();
        var post = o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Post);
        using var d = JsonDocument.Parse(post.Govde!);
        Assert.Equal(new DateTime(2026, 12, 15, 11, 30, 0, DateTimeKind.Utc), d.RootElement.GetProperty("baslangic").GetDateTime().ToUniversalTime());
        Assert.Equal(1, d.RootElement.GetProperty("ilanId").GetInt32());
        Assert.Equal(4, d.RootElement.GetProperty("musteriId").GetInt32());
        Assert.Equal("", vm.YeniAd);
    }

    [Theory]
    [InlineData("25:00")]
    [InlineData("abc")]
    public async Task Gecersiz_saat_reddedilir(string saat)
    {
        using var o = Hazirla();
        var vm = new RandevularViewModel(o.Baglam);
        await vm.YukleAsync();
        vm.YeniIlan = vm.Ilanlar[0]; vm.YeniAd = "a"; vm.YeniTelefon = "1"; vm.YeniSaat = saat;
        await vm.EkleCommand.CalistirAsync();
        Assert.Single(o.Ui.Hatalar);
        Assert.DoesNotContain(o.Handler.Istekler, i => i.Yontem == HttpMethod.Post);
    }
}

public class PanelVeAyarTestleri
{
    [Fact]
    public async Task Panel_verileri_ve_14_gunluk_grafik_olusur()
    {
        using var o = new Ortam();
        var gunler = Enumerable.Range(0, 14).Select(n => new GunlukGoruntulenmeDto(new DateOnly(2026, 12, 1).AddDays(n), n == 13 ? 20 : n % 4)).ToList();
        o.Handler.Json(HttpMethod.Get, "/api/panel", new PanelDto(
            new List<RandevuDto> { new(1, 2, "Daire", null, "Ali", "555", new DateTime(2026, 12, 9, 6, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 9, 6, 30, 0, DateTimeKind.Utc), RandevuDurumu.Onaylandi, null, DateTime.UtcNow) },
            3, 12, 40,
            new List<IlanIlgiDto> { new(1, "A", 10, 2), new(2, "B", 50, 9) },
            new List<IlanIlgiDto> { new(2, "B", 50, 9) }, gunler));
        var vm = new PanelViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.Equal(3, vm.BekleyenRandevuSayisi);
        Assert.Equal(12, vm.AktifIlanSayisi);
        Assert.Equal(40, vm.MusteriSayisi);
        Assert.Equal("09:00–09:30", vm.BugunkuRandevular[0].Saat);
        Assert.Equal("B", vm.IlanBasinaIlgi[0].Baslik); // ilgiye göre sıralı
        Assert.Equal(14, vm.Grafik.Count);
        Assert.Equal(PanelViewModel.GrafikYukseklik, vm.Grafik[13].Yukseklik, 3); // en yüksek çubuk tam yükseklik
        Assert.True(vm.Grafik[0].Yukseklik < 2);                                  // 0 değer: düz çizgi
        Assert.Equal("01.12", vm.Grafik[0].Etiket);
        Assert.Equal(vm.Grafik.Sum(g => g.Sayi), vm.ToplamGoruntulenme);
        Assert.Equal("", vm.BugunBosMetni);
    }

    [Fact]
    public void Grafik_hepsi_sifirsa_bolme_hatasi_olmaz()
    {
        var c = PanelViewModel.GrafikHesapla(Enumerable.Range(0, 14).Select(n => new GunlukGoruntulenmeDto(new DateOnly(2026, 1, 1).AddDays(n), 0)).ToList());
        Assert.All(c, x => Assert.Equal(1, x.Yukseklik));
    }

    [Fact]
    public async Task Calisma_saatleri_yuklenir_dogrulanir_ve_PUT_edilir()
    {
        using var o = new Ortam();
        o.Handler.Json(HttpMethod.Get, "/api/musait-saatler", new List<MusaitSaatDto> { new(0, new TimeOnly(10, 0), new TimeOnly(14, 0)), new(1, new TimeOnly(9, 0), new TimeOnly(18, 0)) });
        o.Handler.Yanit(HttpMethod.Put, "/api/musait-saatler", g => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(g.Govde!, System.Text.Encoding.UTF8, "application/json") });
        var vm = new AyarlarViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.Equal(new[] { 1, 0 }, vm.Saatler.Select(s => s.Gun)); // Pazartesi önce, Pazar sona
        Assert.Equal("09:00", vm.Saatler[0].Baslangic);

        vm.Saatler[0].Bitis = "08:00";
        await vm.SaatleriKaydetCommand.CalistirAsync();
        Assert.Contains("bitiş", o.Ui.Hatalar.Single());
        Assert.DoesNotContain(o.Handler.Istekler, i => i.Yontem == HttpMethod.Put);

        vm.Saatler[0].Bitis = "17:30";
        await vm.SaatleriKaydetCommand.CalistirAsync();
        var put = o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Put);
        using var d = JsonDocument.Parse(put.Govde!);
        Assert.Equal(2, d.RootElement.GetArrayLength());
        Assert.Equal("17:30:00", d.RootElement[0].GetProperty("bitis").GetString());
    }

    [Fact]
    public void Ayni_gunde_cakisan_saat_araliklari_reddedilir()
    {
        using var o = new Ortam();
        var vm = new AyarlarViewModel(o.Baglam);
        vm.Saatler.Add(new SaatSatiri { Gun = 2, Baslangic = "09:00", Bitis = "12:00" });
        vm.Saatler.Add(new SaatSatiri { Gun = 2, Baslangic = "11:00", Bitis = "15:00" });
        Assert.Throws<FormHatasi>(() => vm.SaatleriDogrula());
    }

    [Fact]
    public void Adres_ayari_dosyaya_yazilir_gecersiz_adres_reddedilir()
    {
        using var o = new Ortam();
        var vm = new AyarlarViewModel(o.Baglam) { ApiAdresi = "http://emlak.local:7000/" };
        vm.AdresiKaydetCommand.Execute(null);
        Assert.Equal("http://emlak.local:7000", o.Baglam.AyarDeposu.Yukle().ApiAdresi);
        Assert.Equal("http://emlak.local:7000", o.Api.Adres);
        vm.ApiAdresi = "ftp://yanlis";
        vm.AdresiKaydetCommand.Execute(null);
        Assert.Single(o.Ui.Hatalar);
        Assert.Equal("http://emlak.local:7000", o.Baglam.AyarDeposu.Yukle().ApiAdresi);
    }
}

public class EvSahipleriTestleri
{
    [Fact]
    public async Task Ev_sahibi_eklenir_guncellenir_silinir()
    {
        using var o = new Ortam();
        var liste = new List<EvSahibiDto> { new() { Id = 1, AdSoyad = "Veli" } };
        o.Handler.Json(HttpMethod.Get, "/api/ev-sahipleri", liste);
        o.Handler.Json(HttpMethod.Post, "/api/ev-sahipleri", new EvSahibiDto { Id = 2, AdSoyad = "Yeni" }, HttpStatusCode.Created);
        o.Handler.Json(HttpMethod.Put, "/api/ev-sahipleri/1", new EvSahibiDto { Id = 1, AdSoyad = "Veli K." });
        o.Handler.Yanit(HttpMethod.Delete, "/api/ev-sahipleri/1", _ => new HttpResponseMessage(HttpStatusCode.NoContent));
        var vm = new EvSahipleriViewModel(o.Baglam);
        await vm.YukleAsync();
        Assert.Single(vm.EvSahipleri);

        vm.AdSoyad = "Yeni"; vm.Telefon = " 555 ";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Contains("\"telefon\":\"555\"", o.Handler.Istekler.Single(i => i.Yontem == HttpMethod.Post).Govde);

        vm.Secili = vm.EvSahipleri[0];
        Assert.Equal("Veli", vm.AdSoyad);
        vm.AdSoyad = "Veli K.";
        await vm.KaydetCommand.CalistirAsync();
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Put);
        await vm.SilCommand.CalistirAsync();
        Assert.Contains(o.Handler.Istekler, i => i.Yontem == HttpMethod.Delete);
    }
}
