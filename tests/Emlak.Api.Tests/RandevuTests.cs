using System.Net;
using System.Net.Http.Json;
using Emlak.Data;
using Emlak.Api.Endpoints;
using Emlak.Data.Models;
using Emlak.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Emlak.Api.Tests;

[Collection("api")]
public class RandevuTests
{
    private readonly ApiFactory _f;
    public RandevuTests(ApiFactory f) { _f = f; }

    /// <summary>Gelecekte bir çalışma günü (Pzt-Cmt) için yerel saat 10:00'ın UTC karşılığı; gün kaymasıyla testleri ayırmak için ofset.</summary>
    private static DateTime GelecekSlot(int ofset, int yerelSaat = 10)
    {
        var d = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(3)).AddDays(2 + ofset * 3);
        while (d.DayOfWeek == DayOfWeek.Sunday) d = d.AddDays(1);
        return DateTime.SpecifyKind(d.ToDateTime(new TimeOnly(yerelSaat, 0)).AddHours(-3), DateTimeKind.Utc);
    }

    private async Task<(HttpClient admin, IlanDto ilan)> HazirlaAsync()
    {
        var c = await _f.GirisliIstemciAsync();
        return (c, await IlanTests.OlusturAsync(c, IlanTests.Yeni("Randevu İlanı")));
    }

    [Fact]
    public async Task Veritabani_cakisan_bekleyen_veya_onayli_randevuyu_reddeder_bitisik_ve_reddedilmis_serbest()
    {
        var (_, ilan) = await HazirlaAsync();
        var bas = GelecekSlot(10);
        using var scope = _f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EmlakDbContext>();
        Randevu R(DateTime b, int dk = 30, RandevuDurumu d = RandevuDurumu.Bekliyor) => new()
        { EmlakciId = ilan.EmlakciId, IlanId = ilan.Id, TalepEdenAd = "A", TalepEdenTelefon = "1234567", Baslangic = b, Bitis = b.AddMinutes(dk), Durum = d };

        var ilk = R(bas); db.Randevular.Add(ilk); await db.SaveChangesAsync();

        // Kısmen çakışan
        db.Randevular.Add(R(bas.AddMinutes(15)));
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.True(Yardimcilar.CakismaMi(ex));
        db.ChangeTracker.Clear();

        // Tamamen içinde kalan (onaylı olarak eklense de)
        db.Randevular.Add(R(bas.AddMinutes(5), 10, RandevuDurumu.Onaylandi));
        Assert.True(Yardimcilar.CakismaMi(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())));
        db.ChangeTracker.Clear();

        // Bitişik (30 dk sonra başlayan) serbest
        db.Randevular.Add(R(bas.AddMinutes(30))); await db.SaveChangesAsync();

        // Reddedilen/iptal randevu çakışma sayılmaz; reddedilince yer açılır
        db.Randevular.Add(R(bas, 30, RandevuDurumu.Reddedildi)); await db.SaveChangesAsync();
        var kayit = await db.Randevular.FirstAsync(r => r.Id == ilk.Id);
        kayit.Durum = RandevuDurumu.Reddedildi; await db.SaveChangesAsync();
        db.Randevular.Add(R(bas)); await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Ayni_slota_es_zamanli_iki_talepten_biri_200_digeri_409()
    {
        var (_, ilan) = await HazirlaAsync();
        var slot = GelecekSlot(11);
        var istemciler = new[] { _f.CreateClient(), _f.CreateClient() };
        var sonuclar = await Task.WhenAll(istemciler.Select((c, i) => c.PostAsJsonAsync($"/i/{ilan.HerkeseAcikKod}/randevu",
            new RandevuTalepDto { Ad = "Kişi " + i, Telefon = "0532 000 00 0" + i, Baslangic = slot }, ApiFactory.Json)));
        var kodlar = sonuclar.Select(r => r.StatusCode).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }, kodlar);
        var conflict = sonuclar.Single(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Contains("başka", await conflict.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Randevusu_olan_ilan_onaysiz_silinmez_satilinca_randevu_iptal_olur()
    {
        var (admin, ilan) = await HazirlaAsync();
        var ekle = await admin.PostAsJsonAsync("/api/randevular", new RandevuEkleDto { IlanId = ilan.Id, TalepEdenAd = "A", TalepEdenTelefon = "1234567", Baslangic = GelecekSlot(20) }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, ekle.StatusCode);
        var id = (await ekle.Content.ReadFromJsonAsync<RandevuDto>(ApiFactory.Json))!.Id;

        var red = await admin.DeleteAsync($"/api/ilanlar/{ilan.Id}");
        Assert.Equal(HttpStatusCode.Conflict, red.StatusCode);
        Assert.Contains("1 randevu", await red.Content.ReadAsStringAsync());

        (await admin.PatchAsJsonAsync($"/api/ilanlar/{ilan.Id}/durum", new DurumDegistirDto(IlanDurumu.Satildi), ApiFactory.Json)).EnsureSuccessStatusCode();
        var liste = (await admin.GetFromJsonAsync<List<RandevuDto>>("/api/randevular", ApiFactory.Json))!;
        Assert.Equal(RandevuDurumu.Iptal, liste.Single(r => r.Id == id).Durum);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/api/ilanlar/{ilan.Id}?onay=true")).StatusCode);
    }

    [Fact]
    public async Task Slotlar_dolu_saati_gostermez_ve_red_sonrasi_yeniden_acilir()
    {
        var (admin, ilan) = await HazirlaAsync();
        var slot = GelecekSlot(12);
        var tarih = slot.AddHours(3).ToString("yyyy-MM-dd");
        var anon = _f.CreateClient();

        async Task<bool> SlotVarMi() =>
            (await anon.GetFromJsonAsync<List<SlotDto>>($"/i/{ilan.HerkeseAcikKod}/slotlar?tarih={tarih}", ApiFactory.Json))!.Any(s => s.Baslangic == slot);

        Assert.True(await SlotVarMi());
        var r = await anon.PostAsJsonAsync($"/i/{ilan.HerkeseAcikKod}/randevu", new RandevuTalepDto { Ad = "Ali", Telefon = "05320000000", Baslangic = slot }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.False(await SlotVarMi());

        var rd = (await admin.GetFromJsonAsync<List<RandevuDto>>($"/api/randevular?durum=bekliyor&tarih={tarih}", ApiFactory.Json))!.Single(x => x.IlanId == ilan.Id);
        Assert.Equal(RandevuDurumu.Bekliyor, rd.Durum);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsync($"/api/randevular/{rd.Id}/onayla", null)).StatusCode);
        Assert.False(await SlotVarMi());                                                   // onaylı da yer tutar
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PatchAsync($"/api/randevular/{rd.Id}/reddet", null)).StatusCode); // onaylıdan reddedilemez
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsync($"/api/randevular/{rd.Id}/iptal", null)).StatusCode);
        Assert.True(await SlotVarMi());
    }

    [Fact]
    public async Task Gecersiz_saat_gecmis_tarih_ve_kotu_telefon_reddedilir()
    {
        var (_, ilan) = await HazirlaAsync();
        var anon = _f.CreateClient();
        var slot = GelecekSlot(13);
        Task<HttpResponseMessage> Gonder(DateTime b, string tel = "05320000000") =>
            anon.PostAsJsonAsync($"/i/{ilan.HerkeseAcikKod}/randevu", new RandevuTalepDto { Ad = "X", Telefon = tel, Baslangic = b }, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(slot.AddMinutes(10))).StatusCode);            // hizasız
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(slot.AddHours(-5))).StatusCode);              // mesai dışı (05:00)
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(DateTime.UtcNow.AddDays(-2))).StatusCode);    // geçmiş
        Assert.Equal(HttpStatusCode.BadRequest, (await Gonder(slot, "abc")).StatusCode);                    // telefon
        Assert.Equal(HttpStatusCode.BadRequest, (await anon.GetAsync($"/i/{ilan.HerkeseAcikKod}/slotlar?tarih=2020-01-01")).StatusCode);
    }

    [Fact]
    public async Task Emlakci_elle_ekledigi_cakisan_randevu_409()
    {
        var (admin, ilan) = await HazirlaAsync();
        var slot = GelecekSlot(14);
        var dto = new RandevuEkleDto { IlanId = ilan.Id, TalepEdenAd = "Elle", TalepEdenTelefon = "1234567", Baslangic = slot };
        var r1 = await admin.PostAsJsonAsync("/api/randevular", dto, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, r1.StatusCode);
        Assert.Equal(RandevuDurumu.Onaylandi, (await r1.Content.ReadFromJsonAsync<RandevuDto>(ApiFactory.Json))!.Durum);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync("/api/randevular", dto with { Baslangic = slot.AddMinutes(15) }, ApiFactory.Json)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync("/api/randevular", dto with { Bitis = slot.AddMinutes(-5) }, ApiFactory.Json)).StatusCode);
    }

    [Fact]
    public async Task Talep_musteriye_cevrilir_tekrarinda_ayni_musteri_doner()
    {
        var (c, ilan) = await HazirlaAsync();
        var tel = "0533 " + Random.Shared.Next(1_000_000, 9_999_999);
        var ekle = await c.PostAsJsonAsync("/api/randevular", new RandevuEkleDto
        { IlanId = ilan.Id, TalepEdenAd = "Çevrilecek Kişi", TalepEdenTelefon = tel, Baslangic = GelecekSlot(30, 7) }, ApiFactory.Json);
        Assert.Equal(HttpStatusCode.Created, ekle.StatusCode);
        var r = (await ekle.Content.ReadFromJsonAsync<RandevuDto>(ApiFactory.Json))!;
        Assert.Null(r.MusteriId);

        async Task<MusteriyeCevirDto> Cevir()
        {
            var y = await c.PostAsync($"/api/randevular/{r.Id}/musteri", null);
            Assert.Equal(HttpStatusCode.OK, y.StatusCode);
            return (await y.Content.ReadFromJsonAsync<MusteriyeCevirDto>(ApiFactory.Json))!;
        }
        var ilk = await Cevir();
        Assert.True(ilk.Yeni);
        Assert.Equal(tel, ilk.Musteri.Telefon);
        var ikinci = await Cevir();
        Assert.False(ikinci.Yeni);
        Assert.Equal(ilk.Musteri.Id, ikinci.Musteri.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await c.PostAsync("/api/randevular/999999/musteri", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _f.CreateClient().PostAsync($"/api/randevular/{r.Id}/musteri", null)).StatusCode);
    }
}
