using DevExpress.XtraEditors;
using DevExpress.XtraMap;
using Emlak.Data.Services;
using Emlak.WinForms.Altyapi;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// İlan ekle/düzenle penceresinden açılır: emlakçı haritayı sürükleyip yakınlaştırır ve evin yerine tıklar.
/// Tıklanan yere iğne konur; "Tamam" ile seçilen enlem/boylam geri döner.
/// </summary>
public sealed class KonumSecFormu : XtraForm
{
    private const int SurukleEsigi = 4; // piksel: bundan fazla kayan fare, tıklama değil haritayı kaydırma sayılır

    private readonly MapControl _harita;
    private readonly MapItemStorage _igneler;
    private readonly LabelControl _durum = new() { AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill };
    private Point _basilanNokta;

    public double? Enlem { get; private set; }
    public double? Boylam { get; private set; }

    /// <param name="enlem">Mevcut konum (varsa iğne burada başlar).</param>
    /// <param name="il">Konum yoksa harita bu il/ilçeye yakınlaşarak açılır.</param>
    public KonumSecFormu(double? enlem, double? boylam, string? il, string? ilce, string? mahalle)
    {
        Text = "Haritadan konum seç";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 640);
        MinimumSize = new Size(600, 450);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _harita = HaritaYardimcisi.Olustur(out _igneler, out _);
        _harita.MouseDown += (_, e) => _basilanNokta = e.Location;
        _harita.MouseUp += HaritaTiklandi;

        var ipucu = new LabelControl
        {
            Text = "Haritayı sürükleyerek kaydırın, fare tekerleğiyle yakınlaştırın. Evin bulunduğu yere tıklayın.",
            Dock = DockStyle.Top,
            AutoSizeMode = LabelAutoSizeMode.None,
            Height = 30,
            Padding = new Padding(10, 8, 10, 0)
        };

        var tamam = new SimpleButton { Text = "Tamam", Width = 110, Height = 32, DialogResult = DialogResult.OK };
        var vazgec = new SimpleButton { Text = "Vazgeç", Width = 110, Height = 32, DialogResult = DialogResult.Cancel };
        var kaldir = new SimpleButton { Text = "Konumu kaldır", Width = 120, Height = 32 };
        kaldir.Click += (_, _) => KonumAyarla(null, null);

        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, Width = 380, BackColor = Color.Transparent };
        dugmeler.Controls.Add(vazgec);
        dugmeler.Controls.Add(tamam);
        dugmeler.Controls.Add(kaldir);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder, Padding = new Padding(12, 8, 12, 8) };
        alt.Controls.Add(_durum);
        alt.Controls.Add(dugmeler);
        _durum.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;

        Controls.Add(_harita);
        Controls.Add(ipucu);
        Controls.Add(alt);
        _harita.BringToFront();
        AcceptButton = tamam;
        CancelButton = vazgec;

        KonumAyarla(enlem, boylam);
        if (enlem is { } en && boylam is { } bo)
        {
            _harita.CenterPoint = new GeoPoint(en, bo);
            _harita.ZoomLevel = 16;
        }
        else if (KonumRehberi.Bul(il, ilce, mahalle) is { } yakin)
        {
            _harita.CenterPoint = new GeoPoint(yakin.Enlem, yakin.Boylam);
            _harita.ZoomLevel = yakin.Ayrinti switch { 3 => 15, 2 => 13, _ => 11 };
        }
    }

    private void HaritaTiklandi(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (Math.Abs(e.X - _basilanNokta.X) > SurukleEsigi || Math.Abs(e.Y - _basilanNokta.Y) > SurukleEsigi) return;
        var nokta = HaritaYardimcisi.EkrandanKonum(_harita, e.Location);
        KonumAyarla(Math.Round(nokta.Latitude, 6), Math.Round(nokta.Longitude, 6));
    }

    private void KonumAyarla(double? enlem, double? boylam)
    {
        Enlem = enlem;
        Boylam = boylam;
        _igneler.Items.Clear();
        if (enlem is { } en && boylam is { } bo)
        {
            _igneler.Items.Add(new MapPushpin { Location = new GeoPoint(en, bo) });
            _durum.Text = "Seçilen konum: " + HaritaYardimcisi.Metin(en, bo);
        }
        else
        {
            _durum.Text = "Henüz konum seçilmedi.";
        }
    }
}
