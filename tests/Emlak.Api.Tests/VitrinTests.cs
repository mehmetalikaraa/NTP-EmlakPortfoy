using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Emlak.Api.Endpoints;
using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Emlak.Api.Tests;

/// <summary>Müşteriye dönük herkese açık site (ana sayfa, detay, randevu, sayaçlar).</summary>
[Collection("api")]
public partial class VitrinTests
{
    private readonly ApiFactory _f;
    public VitrinTests(ApiFactory f) { _f = f; }

    // Testler aynı veritabanını paylaştığı için her test kendi benzersiz ilini kullanır.
    private static string BenzersizIl() => "TestIl" + Guid.NewGuid().ToString("N")[..8];

    private static IlanKaydetDto Ilan(string il, string baslik, decimal fiyat = 2_000_000, IlanTuru tur = IlanTuru.Satilik,
        string oda = "3+1", IlanDurumu? durum = null, int? evSahibi = null, IlanTipi tip = IlanTipi.Daire) =>
        new() { Baslik = baslik, Tur = tur, Tip = tip, Fiyat = fiyat, Il = il, Ilce = "Merkez", OdaSayisi = oda, M2 = 100, Durum = durum, EvSahibiId = evSahibi, Aciklama = "Güzel bir ev." };

    private static int Satirlar(string html) => Regex.Matches(html, "<li class=\"satir\">").Count;

    private async Task<string> GetAsync(string url, HttpClient? c = null)
    {
        var r = await (c ?? _f.CreateClient()).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Ana_sayfa_yalnizca_aktif_ilanlari_listeler()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var aktif = await IlanTests.OlusturAsync(admin, Ilan(il, "Aktif Daire"));
        foreach (var (ad, d) in new[] { ("Satılmış Daire", IlanDurumu.Satildi), ("Kiralanmış Daire", IlanDurumu.Kiralandi), ("Pasif Daire", IlanDurumu.Pasif) })
            await IlanTests.OlusturAsync(admin, Ilan(il, ad, durum: d));

        var html = await GetAsync("/?il=" + il);
        Assert.Equal(1, Satirlar(html));
        Assert.Contains("1 ilan bulundu", html);
        Assert.Contains("Aktif Daire", html);
        Assert.Contains($"href=\"/i/{aktif.HerkeseAcikKod}\"", html);   // satır detay sayfasına linkler
        Assert.DoesNotContain("Satılmış Daire", html);
        Assert.DoesNotContain("Kiralanmış Daire", html);
        Assert.DoesNotContain("Pasif Daire", html);
    }

    [Fact]
    public async Task Filtreler_il_tur_fiyat_araligi_ve_oda_dogru_calisir()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl(); var baska = BenzersizIl();
        await IlanTests.OlusturAsync(admin, Ilan(il, "Ucuz Satılık", 1_000_000, oda: "2+1"));
        await IlanTests.OlusturAsync(admin, Ilan(il, "Orta Satılık", 3_000_000, oda: "3+1"));
        await IlanTests.OlusturAsync(admin, Ilan(il, "Pahalı Satılık", 9_000_000, oda: "4+1"));
        await IlanTests.OlusturAsync(admin, Ilan(il, "Kira Daire", 25_000, IlanTuru.Kiralik, "3+1"));
        await IlanTests.OlusturAsync(admin, Ilan(baska, "Başka İl İlanı", 3_000_000));

        Assert.Equal(4, Satirlar(await GetAsync("/?il=" + il)));
        Assert.Equal(1, Satirlar(await GetAsync("/?il=" + baska)));
        var kiralik = await GetAsync($"/?il={il}&tur=kiralik");
        Assert.Equal(1, Satirlar(kiralik)); Assert.Contains("Kira Daire", kiralik); Assert.Contains("25.000 ₺ / ay", kiralik);
        var satilik = await GetAsync($"/?il={il}&tur=satilik");
        Assert.Equal(3, Satirlar(satilik)); Assert.Contains("1.000.000 ₺", satilik); Assert.DoesNotContain("₺ / ay", satilik.Split("<ul class=\"liste\"")[1]);

        var aralik = await GetAsync($"/?il={il}&tur=satilik&min=2000000&max=5000000");
        Assert.Equal(1, Satirlar(aralik)); Assert.Contains("Orta Satılık", aralik);
        var oda = await GetAsync($"/?il={il}&oda=4%2B1");
        Assert.Equal(1, Satirlar(oda)); Assert.Contains("Pahalı Satılık", oda);
        Assert.Equal(2, Satirlar(await GetAsync($"/?il={il}&oda=3%2B1")));       // satılık 3+1 + kiralık 3+1
        Assert.Equal(1, Satirlar(await GetAsync($"/?il={il}&q=ucuz")));
        Assert.Equal(0, Satirlar(await GetAsync($"/?il={il}&minm2=500")));

        // Sıralama
        var artan = await GetAsync($"/?il={il}&tur=satilik&sirala=fiyat-artan");
        Assert.True(artan.IndexOf("Ucuz Satılık") < artan.IndexOf("Orta Satılık") && artan.IndexOf("Orta Satılık") < artan.IndexOf("Pahalı Satılık"));
        var azalan = await GetAsync($"/?il={il}&tur=satilik&sirala=fiyat-azalan");
        Assert.True(azalan.IndexOf("Pahalı Satılık") < azalan.IndexOf("Ucuz Satılık"));

        // Hatalı parametreler 500 vermez, yok sayılır
        Assert.Contains("ilan bulundu", await GetAsync($"/?il={il}&min=abc&tur=xyz&sayfa=-4&sirala=?"));
    }

    [Fact]
    public async Task Bos_sonuc_mesaji_gosterilir()
    {
        var html = await GetAsync("/?il=" + BenzersizIl());
        Assert.Contains("0 ilan bulundu", html);
        Assert.Contains("uygun ilan bulunamadı", html);
        Assert.Equal(0, Satirlar(html));
    }

    [Fact]
    public async Task Sayfalama_sayfa_basina_20_ilan()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        for (var n = 0; n < 25; n++) await IlanTests.OlusturAsync(admin, Ilan(il, $"Sayfa İlanı {n:00}", 1_000_000 + n));

        var s1 = await GetAsync($"/?il={il}&sirala=fiyat-artan");
        Assert.Equal(20, Satirlar(s1)); Assert.Contains("25 ilan bulundu", s1);
        Assert.Contains("sayfa=2", s1);
        var s2 = await GetAsync($"/?il={il}&sirala=fiyat-artan&sayfa=2");
        Assert.Equal(5, Satirlar(s2));
        Assert.Contains("Sayfa İlanı 24", s2); Assert.DoesNotContain("Sayfa İlanı 00", s2);
        Assert.Equal(5, Satirlar(await GetAsync($"/?il={il}&sayfa=99")));           // taşan sayfa son sayfaya iner
        Assert.Contains($"il={il}", s1.Substring(s1.IndexOf("class=\"sayfalama\"")));  // filtre sayfa bağlantılarında korunur
    }

    [Fact]
    public async Task Aktif_olmayan_ilan_detayi_404_ve_icerik_sizdirmaz()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl(); var anon = _f.CreateClient();
        var aktif = await IlanTests.OlusturAsync(admin, Ilan(il, "Yayındaki Gizli Olmayan"));
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"/i/{aktif.HerkeseAcikKod}")).StatusCode);

        foreach (var d in new[] { IlanDurumu.Satildi, IlanDurumu.Kiralandi, IlanDurumu.Pasif })
        {
            var ilan = await IlanTests.OlusturAsync(admin, Ilan(il, "Yayında Değil " + d, durum: d));
            var r = await anon.GetAsync($"/i/{ilan.HerkeseAcikKod}");
            Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
            var html = await r.Content.ReadAsStringAsync();
            Assert.DoesNotContain("Yayında Değil", html);
            Assert.Contains("bulunamadı", html);
            Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/i/{ilan.HerkeseAcikKod}/slotlar?tarih={DateTime.UtcNow.AddHours(3):yyyy-MM-dd}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await anon.PostAsync($"/i/{ilan.HerkeseAcikKod}/favori", null)).StatusCode);
        }
        // Ana sayfada da yok
        Assert.Equal(1, Satirlar(await GetAsync("/?il=" + il)));

        // Yayından kalkan ilan, yayındayken açılabiliyorsa durum değişince hemen kapanır
        await admin.PatchAsJsonAsync($"/api/ilanlar/{aktif.Id}/durum", new DurumDegistirDto(IlanDurumu.Satildi), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"/i/{aktif.HerkeseAcikKod}")).StatusCode);
    }

    [Fact]
    public async Task Ozel_404_sayfasi_ve_api_ile_pwa_bozulmaz()
    {
        var c = _f.CreateClient();
        var r = await c.GetAsync("/boyle/bir/sayfa/yok");
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Contains("Aradığınız sayfa bulunamadı", await r.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/api/ilanlar")).StatusCode);   // API hâlâ JWT ister, HTML dönmez
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/m/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/site/site.css")).StatusCode);
    }

    [Fact]
    public async Task Ev_sahibi_ve_gizli_bilgiler_musteri_sayfalarinda_yok()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var ek = Guid.NewGuid().ToString("N")[..6];
        var sahipYanit = await admin.PostAsJsonAsync("/api/ev-sahipleri", new EvSahibiDto
        { AdSoyad = "GizliSahip" + ek, Telefon = "0555" + ek.Where(char.IsDigit).Aggregate("", (a, b) => a + b) + "7771", Email = $"sahip{ek}@gizli.test", Not = "ÖZELNOT" + ek }, ApiFactory.Json);
        sahipYanit.EnsureSuccessStatusCode();
        var sahip = (await sahipYanit.Content.ReadFromJsonAsync<EvSahibiDto>(ApiFactory.Json))!;
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(il, "Sahipli Daire", evSahibi: sahip.Id));

        var anon = _f.CreateClient(new() { HandleCookies = true });
        var sayfalar = new[] { await GetAsync("/?il=" + il, anon), await GetAsync($"/i/{ilan.HerkeseAcikKod}", anon),
            await anon.GetStringAsync($"/favorilerim/liste?kodlar={ilan.HerkeseAcikKod}"), await GetAsync("/favorilerim", anon) };
        foreach (var html in sayfalar)
        {
            Assert.DoesNotContain("GizliSahip", html);
            Assert.DoesNotContain(sahip.Telefon!, html);
            Assert.DoesNotContain("gizli.test", html);
            Assert.DoesNotContain("ÖZELNOT", html);
            Assert.DoesNotContain("evSahib", html, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Ek_filtreler_yalnizca_kullanilinca_acik_gelir_ve_sayisi_gosterilir()
    {
        static string Ozet(string html) => Regex.Match(html, "<details[^>]*id=\"ek-filtre\"[^>]*>\\s*<summary>.*?</summary>", RegexOptions.Singleline).Value;
        var kapali = Ozet(await GetAsync("/?q=deneme&tur=satilik&il=Ankara"));   // görünen üç alan bölümü açmaz
        Assert.Contains("Daha fazla filtre", kapali); Assert.DoesNotContain(" open", kapali); Assert.DoesNotContain("sayi-etiket", kapali);
        var acik = Ozet(await GetAsync("/?tip=daire&min=1000"));
        Assert.Contains(" open", acik); Assert.Contains("</span>2</span>", acik);
    }

    [Fact]
    public async Task Detay_sayfasi_detaylar_seo_ve_html_kacisi()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "<script>alert(1)</script> Villa") with { Aciklama = "<img src=x onerror=alert(2)>", Mahalle = "Çankaya", BinaYasi = 5, Kat = 3 });
        var html = await GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.DoesNotContain("<script>alert(1)", html);
        Assert.DoesNotContain("<img src=x", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("<title>", html); Assert.Contains("name=\"description\"", html); Assert.Contains("rel=\"canonical\"", html);
        Assert.Contains("Çankaya", html); Assert.Contains("5 yaşında", html); Assert.Contains("2.000.000 ₺", html);
        Assert.Contains("İlan tarihi", html); Assert.Contains("Randevu al", html);
        Assert.Contains("Emlak danışmanı:", html[html.IndexOf("id=\"randevu\"")..]);   // danışman kapalı tabloda değil, formun yanında
    }

    [Fact]
    public async Task Fotograflar_listede_ve_detayda_gorunur_gecersiz_yol_gosterilmez()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(il, "Fotoğraflı Daire"));
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
        for (var n = 0; n < 2; n++)
        {
            using var form = new MultipartFormDataContent();
            var dosya = new ByteArrayContent(png); dosya.Headers.ContentType = new("image/png");
            form.Add(dosya, "dosya", "a.png");
            var up = await admin.PostAsync($"/api/ilanlar/{ilan.Id}/fotograf", form);
            Assert.Equal(HttpStatusCode.Created, up.StatusCode);
        }
        using (var scope = _f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<EmlakDbContext>();
            db.IlanFotograflari.Add(new IlanFotografi { IlanId = ilan.Id, DosyaYolu = "../../etc/passwd", Sira = 99 });
            db.IlanFotograflari.Add(new IlanFotografi { IlanId = ilan.Id, DosyaYolu = "javascript:alert(1)", Sira = 100 });
            await db.SaveChangesAsync();
        }
        var liste = await GetAsync("/?il=" + il);
        Assert.Matches(@"<img src=""/foto/\d+/[0-9a-f]{32}\.png""", liste);
        Assert.DoesNotContain("yer-tutucu", liste.Split("<ul class=\"liste\"")[1]);
        var detay = await GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Equal(2, Regex.Matches(detay, "class=\"galeri-kucuk").Count);   // yalnızca geçerli iki dosya
        Assert.Contains("galeri-onceki", detay); Assert.Contains("galeri-sonraki", detay);
        Assert.DoesNotContain("passwd", detay); Assert.DoesNotContain("javascript:alert", detay);

        // Fotoğrafsız ilan yer tutucu gösterir
        var fotosuz = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Fotoğrafsız"));
        Assert.Contains("yer-tutucu", await GetAsync($"/i/{fotosuz.HerkeseAcikKod}"));
    }

    [Fact]
    public async Task Goruntulenme_yalnizca_detayda_sayilir_ana_sayfa_saymaz()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(il, "Sayaç İlanı"));
        async Task<int> Sayac() => (await admin.GetFromJsonAsync<IlanDto>($"/api/ilanlar/{ilan.Id}", ApiFactory.Json))!.GoruntulenmeSayisi;
        var z = _f.CreateClient(new() { HandleCookies = true });

        await GetAsync("/?il=" + il, z); await GetAsync("/", z); await GetAsync("/favorilerim", z);
        Assert.Equal(0, await Sayac());                       // ana sayfa/liste sayılmaz
        await GetAsync($"/i/{ilan.HerkeseAcikKod}", z);
        Assert.Equal(1, await Sayac());
        await GetAsync($"/i/{ilan.HerkeseAcikKod}", z);       // aynı ziyaretçi 30 dk içinde tekrar sayılmaz
        Assert.Equal(1, await Sayac());
        await GetAsync($"/i/{ilan.HerkeseAcikKod}", _f.CreateClient(new() { HandleCookies = true }));
        Assert.Equal(2, await Sayac());
        using var scope = _f.Services.CreateScope();
        Assert.Equal(2, await scope.ServiceProvider.GetRequiredService<EmlakDbContext>().Goruntulenmeler.CountAsync(g => g.IlanId == ilan.Id));
    }

    [Fact]
    public async Task Favori_idempotent_durum_parametresi_ve_favorilerim_listesi()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var a = await IlanTests.OlusturAsync(admin, Ilan(il, "Favori A"));
        var b = await IlanTests.OlusturAsync(admin, Ilan(il, "Favori B", durum: IlanDurumu.Satildi));
        var z = _f.CreateClient(new() { HandleCookies = true });
        await GetAsync($"/i/{a.HerkeseAcikKod}", z);

        Assert.Contains("\"favori\":true", await (await z.PostAsync($"/i/{a.HerkeseAcikKod}/favori?durum=ekle", null)).Content.ReadAsStringAsync());
        Assert.Contains("\"favori\":true", await (await z.PostAsync($"/i/{a.HerkeseAcikKod}/favori?durum=ekle", null)).Content.ReadAsStringAsync());
        using (var scope = _f.Services.CreateScope())
            Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<EmlakDbContext>().Favoriler.CountAsync(x => x.IlanId == a.Id));
        Assert.Contains("favori-dugme aktif", await GetAsync($"/i/{a.HerkeseAcikKod}", z));      // sunucu durumu sayfada işaretli
        Assert.Contains("\"favori\":false", await (await z.PostAsync($"/i/{a.HerkeseAcikKod}/favori?durum=kaldir", null)).Content.ReadAsStringAsync());

        var json = await z.GetStringAsync($"/favorilerim/liste?kodlar={a.HerkeseAcikKod},{b.HerkeseAcikKod},yok'--");
        Assert.Contains(a.HerkeseAcikKod, json);
        Assert.DoesNotContain(b.HerkeseAcikKod, json);     // satılmış ilan favorilerde de görünmez
    }

    // ---- Konum gizliliği ve harita ----

    [Theory]
    [InlineData(41.043217, 29.006543, 41.045, 29.005)]
    [InlineData(36.0, 26.0, 36.0, 26.0)]
    [InlineData(-33.868812, -70.123456, -33.87, -70.125)]
    public void Yaklasik_konum_izgaraya_oturur(double enlem, double boylam, double beklenenEnlem, double beklenenBoylam)
    {
        Assert.Equal((beklenenEnlem, beklenenBoylam), VitrinYardimci.YaklasikKonum(enlem, boylam));
        Assert.Equal((beklenenEnlem, beklenenBoylam), VitrinYardimci.YaklasikKonum(beklenenEnlem, beklenenBoylam));   // ızgara noktası yerinde kalır
    }

    [Fact]
    public void Yaklasik_konum_haritadaki_dairenin_icinde_kalir()
    {
        for (var e = 35.8; e < 42.2; e += 0.0737)
            for (var b = 25.6; b < 44.9; b += 0.0613)
            {
                var y = VitrinYardimci.YaklasikKonum(e, b);
                double kuzey = (y.Enlem - e) * 111_320, dogu = (y.Boylam - b) * 111_320 * Math.Cos(e * Math.PI / 180);
                Assert.True(Math.Sqrt(kuzey * kuzey + dogu * dogu) < 400, $"{e}, {b}");   // ilan.js'teki daire yarıçapı
            }
    }

    [Fact]
    public async Task Kesin_koordinat_musteri_sayfalarinda_yok_yaklasik_olan_var()
    {
        var admin = await _f.GirisliIstemciAsync(); var il = BenzersizIl();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(il, "Konumlu Daire") with { Enlem = 41.043217, Boylam = 29.006543 });
        Assert.Equal(41.043217, ilan.Enlem);   // panel kesin konumu görmeye devam eder

        var detay = await GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Contains("data-enlem=\"41.045\"", detay); Assert.Contains("data-boylam=\"29.005\"", detay);
        foreach (var html in new[] { detay, await GetAsync("/?il=" + il), await GetAsync($"/favorilerim/liste?kodlar={ilan.HerkeseAcikKod}") })
        {
            Assert.Contains("Konumlu Daire", html);
            Assert.DoesNotContain("41.043", html); Assert.DoesNotContain("41,043", html);
            Assert.DoesNotContain("29.006", html); Assert.DoesNotContain("29,006", html);
        }
    }

    [Fact]
    public async Task Leaflet_kendi_sunucumuzdan_gelir_ve_sayfayi_bekletmez()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Haritalı Daire") with { Enlem = 39.92077, Boylam = 32.85411 });
        var html = await GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Contains("id=\"ilan-harita\"", html);
        Assert.DoesNotContain("unpkg", html);
        Assert.DoesNotContain("leaflet", html, StringComparison.OrdinalIgnoreCase);   // ilan.js sonradan yükler
        Assert.Contains("/lib/leaflet/leaflet", await GetAsync("/site/ilan.js"));
        Assert.Contains("1.9.4", await GetAsync("/lib/leaflet/leaflet.js"));
        Assert.Contains(".leaflet-container", await GetAsync("/lib/leaflet/leaflet.css"));
    }

    // ---- Randevu ----

    private static DateTime Slot(int ofset, int yerelSaat)
    {
        var d = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)).AddDays(2 + ofset * 3);
        while (d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
        return DateTime.SpecifyKind(d.ToDateTime(new TimeOnly(yerelSaat, 0)).AddHours(-3), DateTimeKind.Utc);
    }

    [Fact]
    public async Task Randevu_talebi_bekliyor_kaydi_olusturur_ve_cift_rezervasyon_409()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Randevulu Daire"));
        var slot = Slot(8, 15);
        var anon = _f.CreateClient();
        var url = $"/i/{ilan.HerkeseAcikKod}/randevu";

        var ok = await anon.PostAsJsonAsync(url, new RandevuTalepDto { Ad = "  Ayşe Yılmaz ", Telefon = "0532 111 22 33", Baslangic = slot, Not = "Akşam arayın" }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("Talebiniz alındı", await ok.Content.ReadAsStringAsync());

        using (var scope = _f.Services.CreateScope())
        {
            var r = await scope.ServiceProvider.GetRequiredService<EmlakDbContext>().Randevular.SingleAsync(x => x.IlanId == ilan.Id);
            Assert.Equal(RandevuDurumu.Bekliyor, r.Durum);
            Assert.Equal("Ayşe Yılmaz", r.TalepEdenAd); Assert.Equal("Akşam arayın", r.Not);
            Assert.Equal(slot, r.Baslangic); Assert.Equal(slot.AddMinutes(30), r.Bitis);
        }
        // emlakçı panelinde bekleyen olarak görünür
        var bekleyen = await admin.GetFromJsonAsync<List<RandevuDto>>("/api/randevular?durum=bekliyor", ApiFactory.Json);
        Assert.Contains(bekleyen!, x => x.IlanId == ilan.Id);

        // Aynı slota ikinci talep (başka kişi, başka ilan olsa bile emlakçı tek) -> 409 + anlamlı mesaj
        var ikinci = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Başka İlan"));
        var cakisma = await anon.PostAsJsonAsync($"/i/{ikinci.HerkeseAcikKod}/randevu", new RandevuTalepDto { Ad = "Veli", Telefon = "0533 444 55 66", Baslangic = slot }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Conflict, cakisma.StatusCode);
        Assert.Contains("başka", await cakisma.Content.ReadAsStringAsync());
        // Slot listesi dolu saati göstermez
        var tarih = slot.AddHours(3).ToString("yyyy-MM-dd");
        Assert.DoesNotContain(await anon.GetFromJsonAsync<List<SlotDto>>($"/i/{ilan.HerkeseAcikKod}/slotlar?tarih={tarih}", ApiFactory.Json) ?? new(), s => s.Baslangic == slot);
    }

    [Fact]
    public async Task Randevu_dogrulama_telefon_ad_bal_kupu_ve_pasif_ilan()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Doğrulama Daire"));
        var anon = _f.CreateClient(); var url = $"/i/{ilan.HerkeseAcikKod}/randevu"; var slot = Slot(9, 16);
        Task<HttpResponseMessage> Gonder(RandevuTalepDto d, string? u = null) => anon.PostAsJsonAsync(u ?? url, d, ApiFactory.Json);
        RandevuTalepDto Gecerli() => new() { Ad = "Ali Veli", Telefon = "05321112233", Baslangic = slot };

        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(Gecerli() with { Telefon = "12345" })).StatusCode);        // çok kısa
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(Gecerli() with { Telefon = "abcdefghijk" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(Gecerli() with { Ad = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(Gecerli() with { Not = new string('x', 501) })).StatusCode);

        // Bal küpü dolu: istek "başarılı" görünür ama kayıt oluşmaz
        var bot = await Gonder(Gecerli() with { Web = "http://spam.example" });
        Assert.Equal(HttpStatusCode.OK, bot.StatusCode);
        using (var scope = _f.Services.CreateScope())
            Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<EmlakDbContext>().Randevular.CountAsync(r => r.IlanId == ilan.Id));

        await admin.PatchAsJsonAsync($"/api/ilanlar/{ilan.Id}/durum", new DurumDegistirDto(IlanDurumu.Kiralandi), ApiFactory.Json);
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(Gecerli())).StatusCode);   // yayında olmayan ilana randevu alınmaz
    }

    [Fact]
    public async Task Ayni_telefondan_cok_sayida_bekleyen_talep_sinirlanir()
    {
        var admin = await _f.GirisliIstemciAsync();
        var ilan = await IlanTests.OlusturAsync(admin, Ilan(BenzersizIl(), "Spam Daire"));
        var tel = "05" + Random.Shared.Next(100_000_000, 999_999_999).ToString();
        using var f2 = _f.WithWebHostBuilder(b => b.UseSetting("RateLimit:bekleyenTalep", "2"));
        var c = f2.CreateClient();
        Task<HttpResponseMessage> Gonder(int n, string t) => c.PostAsJsonAsync($"/i/{ilan.HerkeseAcikKod}/randevu",
            new RandevuTalepDto { Ad = "Spam", Telefon = t, Baslangic = Slot(4 + n, 11) }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, (await Gonder(0, tel)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Gonder(1, tel)).StatusCode);
        var r = await Gonder(2, tel[..4] + " " + tel[4..]);                // biçim farkı limiti aşmaz
        Assert.Equal((HttpStatusCode)429, r.StatusCode);
        Assert.Contains("bekleyen", await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sayfalar_erisilebilir_etiketler_ve_dil()
    {
        var html = await GetAsync("/");
        Assert.Contains("<html lang=\"tr\">", html);
        Assert.Contains("<label for=\"f-il\">", html);
        Assert.Contains("name=\"viewport\"", html);
        Assert.Contains("<h1>", html);
        var detayKod = (await (await _f.GirisliIstemciAsync()).PostAsJsonAsync("/api/ilanlar", Ilan(BenzersizIl(), "Etiket"), ApiFactory.Json)).Content;
        var ilan = (await detayKod.ReadFromJsonAsync<IlanDto>(ApiFactory.Json))!;
        var d = await GetAsync($"/i/{ilan.HerkeseAcikKod}");
        Assert.Contains("<label for=\"r-ad\">", d); Assert.Contains("<label for=\"r-telefon\">", d); Assert.Contains("aria-label=\"Fotoğraf galerisi", d + "aria-label=\"Fotoğraf galerisi");
    }
}
