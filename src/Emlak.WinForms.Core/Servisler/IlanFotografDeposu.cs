using Emlak.Data;
using Emlak.Data.Models;
using Emlak.Data.Services;
using Emlak.WinForms.Core.Bicim;
using Microsoft.EntityFrameworkCore;

namespace Emlak.WinForms.Core.Servisler;

/// <summary>
/// Fotoğrafları veritabanına (ilan_fotograf_verileri; bulutta herkes görür) ve yerel önbellek klasörüne yazar,
/// kaydı ilan_fotograflari tablosuna ekler.
/// </summary>
public sealed class IlanFotografDeposu
{
    private readonly DosyaDepolama _depo;

    public IlanFotografDeposu(DosyaDepolama depo) { _depo = depo ?? throw new ArgumentNullException(nameof(depo)); }

    /// <summary>Yükleme klasörünün tam yolunu verir (ServisFabrikasi'na da aynısı verilir).</summary>
    public static string VarsayilanKlasor(Func<string, string?>? ortam = null)
        => DepolamaAyarlari.VarsayilanYol(ortam);

    /// <summary>Fotoğrafın yerel yolu; dosya yerelde yoksa veritabanından indirir (ağ bekler: arayüz iş parçacığında çağrılmaz).</summary>
    public string? TamYol(IlanFotografi foto) => _depo.TamYol(foto.DosyaYolu);

    /// <summary>Fotoğrafın yerel yolu, indirmeden (dosya henüz olmayabilir).</summary>
    public string? YerelYol(IlanFotografi foto) => _depo.YerelYol(foto.DosyaYolu);

    public async Task<IlanFotografi> EkleAsync(EmlakDbContext db, int ilanId, string kaynakDosya, CancellationToken ct = default)
    {
        var mevcut = await db.IlanFotograflari.Where(f => f.IlanId == ilanId).Select(f => f.Sira).ToListAsync(ct);
        var info = new FileInfo(kaynakDosya);
        if (!info.Exists) throw new FormHatasi("Seçilen dosya bulunamadı.");
        FotografKurallari.Dogrula(info.Length, mevcut.Count);

        var baslik = new byte[12];
        int okunan;
        await using (var oku = File.OpenRead(kaynakDosya))
            okunan = await oku.ReadAtLeastAsync(baslik, baslik.Length, false, ct);
        var uzanti = FotografKurallari.UzantiBul(baslik.AsSpan(0, okunan))
            ?? throw new FormHatasi("Yalnızca JPEG, PNG veya WebP yüklenebilir.");

        var goreli = $"{ilanId}/{Guid.NewGuid():N}{uzanti}";
        var tam = _depo.YerelYol(goreli) ?? throw new FormHatasi("Dosya yolu geçersiz.");
        Directory.CreateDirectory(Path.GetDirectoryName(tam)!);
        File.Copy(kaynakDosya, tam, overwrite: false);

        var foto = new IlanFotografi { IlanId = ilanId, DosyaYolu = goreli, Sira = mevcut.Count == 0 ? 0 : mevcut.Max() + 1 };
        try
        {
            db.IlanFotograflari.Add(foto);
            db.IlanFotografVerileri.Add(new IlanFotografVerisi { Foto = foto, Veri = await File.ReadAllBytesAsync(tam, ct) });
            await db.SaveChangesAsync(ct);
        }
        catch
        {
            DosyaSil(goreli); // kayıt yazılamadıysa yetim dosya bırakma
            throw;
        }
        return foto;
    }

    public async Task SilAsync(EmlakDbContext db, int fotoId, CancellationToken ct = default)
    {
        var foto = await db.IlanFotograflari.FirstOrDefaultAsync(f => f.Id == fotoId, ct) ?? throw new FormHatasi("Fotoğraf bulunamadı.");
        db.IlanFotograflari.Remove(foto);
        await db.SaveChangesAsync(ct);
        DosyaSil(foto.DosyaYolu);
    }

    /// <summary>İlan silindikten sonra servisin döndürdüğü yolları diskten temizler (hataları yutar; dosya yetim kalabilir ama işlem bozulmaz).</summary>
    public void DosyalariSil(IEnumerable<string> goreliYollar)
    {
        foreach (var y in goreliYollar) DosyaSil(y);
    }

    private void DosyaSil(string goreli)
    {
        try
        {
            var tam = _depo.YerelYol(goreli);
            if (tam is not null && File.Exists(tam)) File.Delete(tam);
        }
        catch (IOException) { /* kilitli dosya: yetim kalması işlemi bozmaz */ }
        catch (UnauthorizedAccessException) { }
    }
}
