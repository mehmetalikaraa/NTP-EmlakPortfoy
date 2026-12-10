using Emlak.Data.Hatalar;

namespace Emlak.Data.YapayZeka;

/// <summary>Yapay zeka katmanı hataları. Mesaj kullanıcıya gösterilebilir; API anahtarı veya yanıt gövdesi içermez.</summary>
public class YapayZekaHatasi : EmlakHatasi
{
    public YapayZekaHatasi(string mesaj, Exception? ic = null) : base(mesaj, ic) { }
}
