namespace Emlak.WinForms.Core.Bicim;

/// <summary>Randevuya ne kadar kaldığını "2 gün 3 saat kaldı" gibi okunur metne çevirir.</summary>
public static class KalanSure
{
    public static string Metin(DateTime hedef, DateTime simdi)
    {
        var fark = hedef - simdi;
        if (fark <= TimeSpan.Zero) return "Başladı / geçti";
        if (fark.TotalMinutes < 1) return "1 dakikadan az kaldı";

        var gun = (int)fark.TotalDays;
        var saat = fark.Hours;
        var dakika = fark.Minutes;
        if (gun > 0) return saat > 0 ? $"{gun} gün {saat} saat kaldı" : $"{gun} gün kaldı";
        if (saat > 0) return dakika > 0 ? $"{saat} saat {dakika} dk kaldı" : $"{saat} saat kaldı";
        return $"{dakika} dk kaldı";
    }
}
