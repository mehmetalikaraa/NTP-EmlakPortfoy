using DevExpress.XtraMap;
using Emlak.Data.Services;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// DevExpress MapControl kurulumu: OpenStreetMap karoları (internet gerekir) + iğnelerin konduğu vektör katmanı.
/// Harita ekranı ve konum seçme penceresi aynı kurulumu kullanır.
/// </summary>
public static class HaritaYardimcisi
{
    /// <summary>OSM karo kullanım kuralı uygulamanın kendini tanıtan bir User-Agent göndermesini ister.</summary>
    private const string KullaniciAjani = "EmlakPortfoy-Masaustu/1.0 (ders projesi)";

    public static MapControl Olustur(out MapItemStorage igneler, out VectorItemsLayer katman)
    {
        var harita = new MapControl
        {
            Dock = DockStyle.Fill,
            MinZoomLevel = 5,
            MaxZoomLevel = 18,
            ZoomLevel = 6,
            CenterPoint = new GeoPoint(KonumRehberi.TurkiyeEnlem, KonumRehberi.TurkiyeBoylam),
            ShowToolTips = true,
        };
        harita.NavigationPanelOptions.Visible = false;

        // Karolar CARTO'nun OpenStreetMap verisiyle çizdiği "Voyager" haritasından gelir (tile.openstreetmap.org
        // masaüstü kütüphanelerinin isteklerini engelliyor). Kalıp string.Format ile doldurulur:
        // {0} alt alan adı (a/b/c), {1} x, {2} y, {3} yakınlık düzeyi.
        var osm = new OpenStreetMapDataProvider { TileUriTemplate = "https://{0}.basemaps.cartocdn.com/rastertiles/voyager/{3}/{1}/{2}.png" };
        osm.WebRequest += (_, e) => e.UserAgent = KullaniciAjani;
        // İndirilen karolar diskte saklanır: aynı bölge ikinci açılışta internetsiz/hızlı gelir.
        osm.CacheOptions.DiskFolder = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Emlak", "harita-onbellek");
        harita.Layers.Add(new ImageLayer { DataProvider = osm });

        igneler = new MapItemStorage();
        katman = new VectorItemsLayer { Data = igneler, ToolTipPattern = "{Baslik}" };
        harita.Layers.Add(katman);
        return harita;
    }

    /// <summary>Ekran noktasını (piksel) coğrafi noktaya çevirir.</summary>
    public static GeoPoint EkrandanKonum(MapControl harita, Point p) =>
        (GeoPoint)harita.ScreenPointToCoordPoint(new MapPoint(p.X, p.Y));

    public static string Metin(double enlem, double boylam) =>
        $"{enlem.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)}, {boylam.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)}";
}
