using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Emlak.Desktop.Core.ViewModels;

namespace Emlak.Desktop.Tests;

/// <summary>
/// WPF Linux'ta çalıştırılamadığından, Views/*.xaml dosyaları dosya sisteminden okunup statik olarak doğrulanır:
/// iyi biçimlilik, kaynak anahtarları (+ StaticResource sırası/kapsamı), TargetName/ElementName başvuruları ve
/// {Binding ...} yollarının ilgili ViewModel'de gerçekten bulunması.
/// </summary>
public class XamlDogrulamaTestleri
{
    private static readonly XNamespace Wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    // GorunumKutusu.Gorunumler ile aynı eşleme (Desktop projesi Windows'a özgü olduğundan burada tekrarlanır).
    private static readonly Dictionary<string, Type> Modeller = new()
    {
        ["Giris"] = typeof(LoginViewModel),
        ["Kabuk"] = typeof(KabukViewModel),
        ["Panel"] = typeof(PanelViewModel),
        ["Ilanlar"] = typeof(IlanlarViewModel),
        ["Musteriler"] = typeof(MusterilerViewModel),
        ["EvSahipleri"] = typeof(EvSahipleriViewModel),
        ["Randevular"] = typeof(RandevularViewModel),
        ["Ayarlar"] = typeof(AyarlarViewModel),
        ["YeniIlanEslesme"] = typeof(YeniIlanEslesmeViewModel),
    };

    private static string ViewsDizini()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d is not null)
        {
            var aday = Path.Combine(d.FullName, "src", "Emlak.Desktop", "Views");
            if (Directory.Exists(aday)) return aday;
            d = d.Parent;
        }
        throw new DirectoryNotFoundException("src/Emlak.Desktop/Views bulunamadı.");
    }

    public static IEnumerable<object[]> Gorunumler() => Modeller.Keys.Select(k => new object[] { k });

    private static XDocument Yukle(string ad) => XDocument.Load(Path.Combine(ViewsDizini(), ad + ".xaml"), LoadOptions.SetLineInfo);

    private static string Konum(XObject o) => o is IXmlLineInfo li && li.HasLineInfo() ? $"satır {li.LineNumber}" : "?";

    // ---------------------------------------------------------------- iyi biçimlilik
    [Fact]
    public void Tum_xaml_dosyalari_iyi_bicimli_ve_gomulu_listeyle_uyumlu()
    {
        var dosyalar = Directory.GetFiles(ViewsDizini(), "*.xaml").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToList();
        Assert.Equal(Modeller.Keys.Append("Tema").OrderBy(x => x), dosyalar);
        foreach (var d in dosyalar) Assert.NotNull(Yukle(d!).Root);
        Assert.Equal(Wpf + "ResourceDictionary", Yukle("Tema").Root!.Name);
    }

    // ---------------------------------------------------------------- kaynaklar
    private static readonly Regex KaynakRe = new(@"\{\s*(StaticResource|DynamicResource)\s+([^\s{}]+)\s*\}", RegexOptions.Compiled);

    private static IEnumerable<(string Tur, string Anahtar, XElement Sahip)> KaynakBasvurulari(XDocument doc)
    {
        foreach (var el in doc.Descendants())
        {
            foreach (var a in el.Attributes())
                foreach (Match m in KaynakRe.Matches(a.Value))
                    yield return (m.Groups[1].Value, m.Groups[2].Value, el);
            if (!el.HasElements && !string.IsNullOrWhiteSpace(el.Value))
                foreach (Match m in KaynakRe.Matches(el.Value))
                    yield return (m.Groups[1].Value, m.Groups[2].Value, el);
        }
    }

    private static List<XElement> Anahtarlilar(XDocument doc) => doc.Descendants().Where(e => e.Attribute(X + "Key") is not null).ToList();

    private static string AnahtarAdi(XElement e) => e.Attribute(X + "Key")!.Value;

    [Fact]
    public void Tema_anahtarlari_tekil_ve_StaticResource_sirasi_dogru()
    {
        var tema = Yukle("Tema");
        var anahtarlar = Anahtarlilar(tema);
        var tekrar = anahtarlar.GroupBy(AnahtarAdi).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        Assert.True(tekrar.Count == 0, "Tema.xaml'de yinelenen anahtar: " + string.Join(", ", tekrar));
        Assert.All(anahtarlar, e => Assert.Equal(tema.Root, e.Parent)); // anahtarlar yalnızca üst düzeyde

        var hatalar = new List<string>();
        foreach (var (tur, ad, sahip) in KaynakBasvurulari(tema))
        {
            var tanim = anahtarlar.FirstOrDefault(e => AnahtarAdi(e) == ad);
            if (tanim is null) { hatalar.Add($"Tema.xaml {Konum(sahip)}: {tur} '{ad}' tanımlı değil"); continue; }
            if (tur == "StaticResource" && !tanim.IsBefore(sahip))
                hatalar.Add($"Tema.xaml {Konum(sahip)}: StaticResource '{ad}' kullanımdan SONRA tanımlanmış (çalışma anında çöker)");
        }
        Assert.True(hatalar.Count == 0, string.Join("\n", hatalar));
    }

    [Theory]
    [MemberData(nameof(Gorunumler))]
    public void Gorunum_kaynak_basvurulari_tanimli(string ad)
    {
        var temaAnahtarlari = Anahtarlilar(Yukle("Tema")).Select(AnahtarAdi).ToHashSet();
        var doc = Yukle(ad);
        var yerel = Anahtarlilar(doc);
        var hatalar = new List<string>();
        foreach (var (tur, anahtar, sahip) in KaynakBasvurulari(doc))
        {
            var tanim = yerel.FirstOrDefault(e => AnahtarAdi(e) == anahtar);
            if (tur == "StaticResource")
            {
                // Görünümler ayrı XamlReader.Load çağrısıyla yüklendiğinden StaticResource yalnızca aynı dosyadaki
                // (önce tanımlanmış ve kapsamı kapsayan) kaynaklara güvenle bağlanabilir; Tema için DynamicResource kullanılır.
                if (tanim is null) { hatalar.Add($"{ad}.xaml {Konum(sahip)}: StaticResource '{anahtar}' bu dosyada tanımlı değil (Tema anahtarları için DynamicResource kullanın)"); continue; }
                if (!tanim.IsBefore(sahip)) hatalar.Add($"{ad}.xaml {Konum(sahip)}: StaticResource '{anahtar}' kullanımdan sonra tanımlanmış");
                var kapsam = tanim.Parent?.Parent; // <X.Resources> -> X
                if (kapsam is null || !sahip.AncestorsAndSelf().Contains(kapsam))
                    hatalar.Add($"{ad}.xaml {Konum(sahip)}: StaticResource '{anahtar}' kapsam dışında");
            }
            else if (tanim is null && !temaAnahtarlari.Contains(anahtar))
                hatalar.Add($"{ad}.xaml {Konum(sahip)}: DynamicResource '{anahtar}' Tema.xaml'de veya dosyada tanımlı değil");
        }
        Assert.True(hatalar.Count == 0, string.Join("\n", hatalar));
    }

    // ---------------------------------------------------------------- TargetName / SourceName / ElementName
    [Theory]
    [InlineData("Tema")]
    [InlineData("Kabuk")]
    [InlineData("Giris")]
    [InlineData("Panel")]
    [InlineData("Ilanlar")]
    [InlineData("Musteriler")]
    [InlineData("EvSahipleri")]
    [InlineData("Randevular")]
    [InlineData("Ayarlar")]
    [InlineData("YeniIlanEslesme")]
    public void Sablon_ve_eleman_adi_basvurulari_gecerli(string ad)
    {
        var doc = Yukle(ad);
        var hatalar = new List<string>();
        static string? Ad(XElement e) => (string?)e.Attribute(X + "Name") ?? (string?)e.Attribute("Name");

        foreach (var el in doc.Descendants())
        {
            foreach (var oznitelik in new[] { "TargetName", "SourceName" })
            {
                var hedef = (string?)el.Attribute(oznitelik);
                if (hedef is null) continue;
                var sablon = el.Ancestors().FirstOrDefault(a => a.Name == Wpf + "ControlTemplate" || a.Name == Wpf + "DataTemplate");
                if (sablon is null) { hatalar.Add($"{ad}.xaml {Konum(el)}: {oznitelik} şablon dışında"); continue; }
                if (!sablon.Descendants().Any(d => Ad(d) == hedef))
                    hatalar.Add($"{ad}.xaml {Konum(el)}: {oznitelik}='{hedef}' şablonda bulunamadı");
            }
            foreach (var a in el.Attributes())
                foreach (Match m in Regex.Matches(a.Value, @"ElementName=([^,}\s]+)"))
                    if (!doc.Descendants().Any(d => Ad(d) == m.Groups[1].Value))
                        hatalar.Add($"{ad}.xaml {Konum(el)}: ElementName='{m.Groups[1].Value}' bulunamadı");
        }
        Assert.True(hatalar.Count == 0, string.Join("\n", hatalar));
    }

    // ---------------------------------------------------------------- Binding yolları
    private static readonly BindingFlags Acik = BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

    private static PropertyInfo? Ozellik(Type t, string ad)
    {
        var p = t.GetProperty(ad, Acik);
        if (p is not null) return p;
        if (t.IsInterface)
            foreach (var i in t.GetInterfaces()) if ((p = i.GetProperty(ad, Acik)) is not null) return p;
        return null;
    }

    /// <summary>Yolu t üzerinde çözer. Çözülemezse null (hata mesajı 'hata' içinde).</summary>
    private static Type? YolCoz(Type t, string yol, out string? hata)
    {
        hata = null;
        var cur = t;
        foreach (var ham in yol.Split('.'))
        {
            var seg = Regex.Replace(ham, @"\[.*\]$", "").Trim();
            if (seg.Length == 0) continue;
            if (seg.StartsWith("(")) return null; // ekli özellik yolu: doğrulanmaz
            var p = Ozellik(cur, seg);
            if (p is null) { hata = $"'{seg}' özelliği {cur.Name} üzerinde yok"; return null; }
            cur = p.PropertyType;
        }
        return cur;
    }

    private static Type? ElemanTuru(Type t)
    {
        if (t.IsArray) return t.GetElementType();
        var ie = (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? t : null)
                 ?? t.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        return ie?.GetGenericArguments()[0];
    }

    private static readonly Regex BindingRe = new(@"\{\s*Binding\b([^{}]*(\{[^{}]*\}[^{}]*)*)\}", RegexOptions.Compiled);

    /// <summary>"{Binding Yol, ...}" ifadesinden yolu ve 'yol dışı kaynak' (ElementName/RelativeSource/Source) bilgisini çıkarır.</summary>
    internal static (string Yol, bool DisKaynak) BindingAyrisim(string icerik)
    {
        var parcalar = new List<string>();
        int derinlik = 0; var sb = new System.Text.StringBuilder();
        foreach (var c in icerik)
        {
            if (c == '{') derinlik++;
            if (c == '}') derinlik--;
            if (c == ',' && derinlik == 0) { parcalar.Add(sb.ToString().Trim()); sb.Clear(); }
            else sb.Append(c);
        }
        parcalar.Add(sb.ToString().Trim());
        var disKaynak = parcalar.Any(p => Regex.IsMatch(p, @"^(ElementName|RelativeSource|Source)\s*="));
        string yol = "";
        foreach (var p in parcalar)
        {
            if (p.StartsWith("Path=")) { yol = p[5..].Trim(); break; }
            if (!p.Contains('=') && p.Length > 0 && ReferenceEquals(p, parcalar[0])) yol = p;
        }
        return (yol, disKaynak);
    }

    private static readonly HashSet<string> OgeBaglamliOzellikler = new()
    {
        "Columns", "ItemTemplate", "ItemContainerStyle", "CellTemplate", "CellEditingTemplate", "RowDetailsTemplate", "RowStyle", "CellStyle"
    };

    private static void Gez(XElement el, Type? ctx, string dosya, List<string> hatalar)
    {
        // Öznitelikler: bu elemanın bağlamında
        if (ctx is not null)
            foreach (var a in el.Attributes())
                foreach (Match m in BindingRe.Matches(a.Value))
                {
                    var (yol, dis) = BindingAyrisim(m.Groups[1].Value);
                    if (dis || yol is "" or ".") continue;
                    YolCoz(ctx, yol, out var hata);
                    if (hata is not null) hatalar.Add($"{dosya}.xaml {Konum(el)}: {a.Name.LocalName}=\"{m.Value}\" -> {hata}");
                }

        // Öğe türü: ItemsSource bağlıysa
        Type? ogeTuru = null;
        var kaynak = (string?)el.Attribute("ItemsSource");
        if (ctx is not null && kaynak is not null && BindingRe.Match(kaynak) is { Success: true } mm)
        {
            var (yol, dis) = BindingAyrisim(mm.Groups[1].Value);
            if (!dis && yol.Length > 0)
            {
                var koleksiyon = YolCoz(ctx, yol, out _);
                ogeTuru = koleksiyon is null ? null : ElemanTuru(koleksiyon);
                if (ogeTuru is not null)
                    foreach (var ozAd in new[] { "DisplayMemberPath", "SelectedValuePath" })
                        if ((string?)el.Attribute(ozAd) is { } op && YolCoz(ogeTuru, op, out var h) is null && h is not null)
                            hatalar.Add($"{dosya}.xaml {Konum(el)}: {ozAd}=\"{op}\" -> {h}");
            }
        }

        foreach (var cocuk in el.Elements())
        {
            var ad = cocuk.Name.LocalName;
            var ozellikElemani = ad.Contains('.');
            var son = ozellikElemani ? ad[(ad.LastIndexOf('.') + 1)..] : "";
            var cocukBaglam = ozellikElemani && ogeTuru is not null && OgeBaglamliOzellikler.Contains(son) ? ogeTuru : ctx;
            Gez(cocuk, cocukBaglam, dosya, hatalar);
        }
    }

    [Theory]
    [MemberData(nameof(Gorunumler))]
    public void Gorunum_binding_yollari_viewmodelde_var(string ad)
    {
        var hatalar = new List<string>();
        Gez(Yukle(ad).Root!, Modeller[ad], ad, hatalar);
        Assert.True(hatalar.Count == 0, string.Join("\n", hatalar));
    }

    [Fact]
    public void Binding_ayrisimi_beklendigi_gibi_calisir()
    {
        Assert.Equal(("Form.Baslik", false), BindingAyrisim(" Form.Baslik"));
        Assert.Equal(("Secili", false), BindingAyrisim(" Secili, Mode=TwoWay"));
        Assert.Equal(("Gunler", true), BindingAyrisim(" Path=Gunler, RelativeSource={RelativeSource AncestorType=DataGrid}"));
        Assert.Equal(("Items.Count", true), BindingAyrisim(" Items.Count, ElementName=grid"));
        Assert.Equal(("Mesgul", false), BindingAyrisim(" Mesgul, Converter={StaticResource BoolGorunur}"));
    }

    [Fact]
    public void Dogrulayici_hatali_binding_yakalar()
    {
        var hatalar = new List<string>();
        var doc = XDocument.Parse(
            "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock Text=\"{Binding OlmayanOzellik}\"/>" +
            "<DataGrid ItemsSource=\"{Binding Ilanlar}\"><DataGrid.Columns><DataGridTextColumn Binding=\"{Binding YokBoyle}\"/></DataGrid.Columns></DataGrid></Grid>",
            LoadOptions.SetLineInfo);
        Gez(doc.Root!, typeof(IlanlarViewModel), "sinama", hatalar);
        Assert.Equal(2, hatalar.Count);
    }
}
