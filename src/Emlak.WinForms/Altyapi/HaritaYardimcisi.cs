using DevExpress.XtraMap;
using Emlak.Data.Services;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// DevExpress MapControl kurulumu: OpenStreetMap karoları (internet gerekir) + iğnelerin konduğu vektör katmanı.
/// Harita ekranı ve konum seçme penceresi aynı kurulumu kullanır.
/// </summary>
public static class HaritaYardimcisi
{
    /// <summary>Bu yakınlıkta Türkiye'nin tamamı harita alanına sığar.</summary>
    public const double TurkiyeYakinligi = 5.3;

    public static MapControl Olustur(out MapItemStorage igneler, out VectorItemsLayer katman)
    {
        var harita = new MapControl
        {
            Dock = DockStyle.Fill,
            MinZoomLevel = 4,
            MaxZoomLevel = 18,
            ZoomLevel = TurkiyeYakinligi,
            CenterPoint = new GeoPoint(KonumRehberi.TurkiyeEnlem, KonumRehberi.TurkiyeBoylam),
            ShowToolTips = true,
        };
        harita.NavigationPanelOptions.Visible = false;

        // Karolar OpenStreetMap'ten, uygulama içi aracı üzerinden gelir (bkz. OsmKaroSunucusu).
        var osm = new OpenStreetMapDataProvider { TileUriTemplate = OsmKaroSunucusu.KaroKalibi };
        harita.Layers.Add(new ImageLayer { DataProvider = osm });

        igneler = new MapItemStorage();
        katman = new VectorItemsLayer { Data = igneler, ToolTipPattern = "{Baslik}" };
        harita.Layers.Add(katman);

        // OSM lisansı gereği harita verisinin kaynağı görünür yazılır.
        var kaynak = new DevExpress.XtraEditors.LabelControl { Text = "© OpenStreetMap katkıcıları", AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Default };
        kaynak.Appearance.BackColor = Color.FromArgb(220, Color.White);
        kaynak.Padding = Tasarim.Olcek(new System.Windows.Forms.Padding(4, 1, 4, 1));
        harita.Controls.Add(kaynak);
        void Yerlestir() => kaynak.Location = new Point(harita.Width - kaynak.Width - 2, harita.Height - kaynak.Height - 2);
        harita.Resize += (_, _) => Yerlestir();
        kaynak.SizeChanged += (_, _) => Yerlestir();
        return harita;
    }

    /// <summary>Ekran noktasını (piksel) coğrafi noktaya çevirir.</summary>
    public static GeoPoint EkrandanKonum(MapControl harita, Point p) =>
        (GeoPoint)harita.ScreenPointToCoordPoint(new MapPoint(p.X, p.Y));

    public static string Metin(double enlem, double boylam) =>
        $"{enlem.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)}, {boylam.ToString("0.000000", System.Globalization.CultureInfo.InvariantCulture)}";
}
