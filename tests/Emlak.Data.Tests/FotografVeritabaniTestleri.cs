using Emlak.Data.Models;
using Emlak.Data.Services;

namespace Emlak.Data.Tests;

/// <summary>Fotoğraflar veritabanında saklanır; başka bilgisayardaki (boş önbellekli) depolama onları indirip gösterir.</summary>
public class FotografVeritabaniTestleri : VeritabaniTestiTabani
{
    public FotografVeritabaniTestleri(VeritabaniFixture vt) : base(vt) { }

    private static string BosKlasor() => Path.Combine(Path.GetTempPath(), "emlak-foto-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task VeritabanindakiFotograf_BaskaBilgisayardaIndirilir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var foto = new IlanFotografi { IlanId = ilan.Id, DosyaYolu = $"{ilan.Id}/{Guid.NewGuid():N}.png" };
        Kapsam.Db.IlanFotograflari.Add(foto);
        Kapsam.Db.IlanFotografVerileri.Add(new IlanFotografVerisi { Foto = foto, Veri = new byte[] { 1, 2, 3, 4 } });
        await Kapsam.Db.SaveChangesAsync();

        var baskaBilgisayar = new DosyaDepolama(new DepolamaAyarlari { Yol = BosKlasor() }).VeritabanindanOku(Vt.Baglanti);
        var yol = baskaBilgisayar.TamYol(foto.DosyaYolu);
        Assert.NotNull(yol);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, await File.ReadAllBytesAsync(yol!));

        // Veritabanında olmayan dosya için yol döner ama dosya oluşmaz.
        Assert.False(File.Exists(baskaBilgisayar.TamYol($"{ilan.Id}/yok.png")));
    }

    [Fact]
    public async Task YalnizcaDiskteOlanEskiFotograflar_VeritabaninaYuklenir()
    {
        var ilan = await Kapsam.Ilanlar.OlusturAsync(YeniIlan());
        var yerel = new DosyaDepolama(new DepolamaAyarlari { Yol = BosKlasor() });
        var goreli = $"{ilan.Id}/{Guid.NewGuid():N}.jpg";
        Directory.CreateDirectory(Path.Combine(yerel.Kok, ilan.Id.ToString()));
        await File.WriteAllBytesAsync(Path.Combine(yerel.Kok, goreli), new byte[] { 9, 8, 7 });
        Kapsam.Db.IlanFotograflari.Add(new IlanFotografi { IlanId = ilan.Id, DosyaYolu = goreli });
        Kapsam.Db.IlanFotograflari.Add(new IlanFotografi { IlanId = ilan.Id, DosyaYolu = $"{ilan.Id}/kayip.jpg" }); // diskte de yok
        await Kapsam.Db.SaveChangesAsync();

        Assert.Equal(1, await FotografVerileri.EksikleriYukleAsync(Kapsam.Db, yerel));
        Assert.Equal(new byte[] { 9, 8, 7 }, FotografVerileri.Oku(Vt.Baglanti, goreli));
        Assert.Equal(0, await FotografVerileri.EksikleriYukleAsync(Kapsam.Db, yerel)); // ikinci kez bir şey yapmaz
    }
}
