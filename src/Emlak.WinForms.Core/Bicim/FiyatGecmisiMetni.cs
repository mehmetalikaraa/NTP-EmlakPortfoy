using Emlak.Data.Models;
using Emlak.Data.Services;

namespace Emlak.WinForms.Core.Bicim;

/// <summary>Fiyat geçmişinin ekrandaki metinleri. Listeler yeniden eskiye sıralı gelir.</summary>
public static class FiyatGecmisiMetni
{
    /// <summary>İlan detayında fiyatın altındaki tıklanabilir satır.</summary>
    public static string Kisa(IReadOnlyList<FiyatDegisimi> degisimler) =>
        degisimler.Count == 0 ? "" : $"{Fark(degisimler[0])} ({Bicimlendirici.Tarih(degisimler[0].Tarih)}) · Fiyat geçmişi";

    public static string Liste(IReadOnlyList<FiyatDegisimi> degisimler) =>
        degisimler.Count == 0 ? "Fiyat hiç değişmedi." : string.Join(Environment.NewLine, degisimler.Select(d =>
            $"{Bicimlendirici.TarihSaat(d.Tarih)}   {Bicimlendirici.Para(d.EskiFiyat)} → {Bicimlendirici.Para(d.YeniFiyat)}   ({Fark(d)})"));

    private static string Fark(FiyatDegisimi d) =>
        $"%{Math.Abs(FiyatKurallari.Yuzde(d.EskiFiyat, d.YeniFiyat))} {(d.YeniFiyat < d.EskiFiyat ? "düştü" : "arttı")}";
}
