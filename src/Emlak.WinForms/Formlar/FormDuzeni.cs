using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.WinForms.Altyapi;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// Pencerelerin ortak yerleşim parçaları: marka logosu, alt düğme çubuğu ve pencere kapatan düğmeler.
/// Ölçek kuralı: süreç "sistem DPI" farkındadır ve pencereler otomatik ölçeklenmez (AutoScaleMode kullanılmaz);
/// yazılar punto olduğu için kendiliğinden, piksel ölçüler ise yalnızca bir kez LogicalToDeviceUnits ile büyür.
/// </summary>
internal static class FormDuzeni
{
    /// <summary>96 DPI'a göre verilen boşlukları ekranın ölçeğine çevirir.</summary>
    public static Padding Bosluk(this Control c, int sol, int ust, int sag, int alt) =>
        new(c.LogicalToDeviceUnits(sol), c.LogicalToDeviceUnits(ust), c.LogicalToDeviceUnits(sag), c.LogicalToDeviceUnits(alt));

    /// <summary>
    /// Yardımcı pencerenin boyutunu ölçekler ve ekranın çalışma alanına sığdırır (%150 ölçekte uzun pencereler taşmasın).
    /// Sahipli pencerelerde varsayılan .NET simgesi gösterilmez.
    /// </summary>
    public static void BoyutAyarla(this Form f, int genislik, int yukseklik, int enAzGenislik = 0, int enAzYukseklik = 0)
    {
        var alan = Screen.FromPoint(Cursor.Position).WorkingArea.Size - f.LogicalToDeviceUnits(new Size(24, 56)); // başlık çubuğu ve kenar payı
        Size Sigdir(Size s) => new(Math.Min(s.Width, alan.Width), Math.Min(s.Height, alan.Height));
        f.ShowIcon = false;
        f.ClientSize = Sigdir(f.LogicalToDeviceUnits(new Size(genislik, yukseklik)));
        if (enAzGenislik > 0) f.MinimumSize = Sigdir(f.LogicalToDeviceUnits(new Size(enAzGenislik, enAzYukseklik)));
    }

    /// <summary>Marka logosu: tealli yuvarlak kare içinde beyaz ev. Teal zemin üzerinde ters renklerle çizilir.</summary>
    public static void LogoCiz(Graphics g, RectangleF alan, bool ters = false)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tasarim.Yuvarlak(alan, alan.Width * 0.28f))
        using (Brush firca = ters ? new SolidBrush(Color.White) : new LinearGradientBrush(alan, Color.FromArgb(20, 160, 148), Tasarim.Birincil, 60f))
            g.FillPath(firca, yol);
        Tasarim.IkonCiz(g, Tasarim.IkEv, alan, ters ? Tasarim.Birincil : Color.White, alan.Width * 0.52f);
    }

    /// <summary>Ortak stildeki düğme; yüksekliği alt çubuğa göre ölçeklenir, genişliği metne göre belirlenir.</summary>
    public static SimpleButton Dugme(string metin, Func<Task> eylem, bool birincil = false)
    {
        var d = UiYardimcisi.Dugme(metin, eylem, 0, birincil);
        d.Height = d.LogicalToDeviceUnits(36);
        return d;
    }

    /// <summary>Tıklanınca pencereyi verilen sonuçla kapatan düğme (sessiz stil; onay düğmesi için birincil).</summary>
    public static SimpleButton SonucDugmesi(string metin, DialogResult sonuc, bool birincil = false)
    {
        var d = Dugme(metin, () => Task.CompletedTask, birincil);
        d.DialogResult = sonuc;
        return d;
    }

    /// <summary>
    /// Pencerenin altındaki düğme çubuğu. sag: en sağdakinden başlayarak; sol: soldan sağa.
    /// sol tek ve Dock=Fill bir kontrolse (durum metni gibi) kalan alanı doğrudan kaplar.
    /// </summary>
    public static PanelControl AltCubuk(Control[] sag, params Control[] sol)
    {
        var cubuk = new PanelControl { Dock = DockStyle.Bottom, BorderStyle = BorderStyles.NoBorder };
        cubuk.Height = cubuk.LogicalToDeviceUnits(56);
        cubuk.Padding = cubuk.Bosluk(16, 10, 8, 10); // düğmelerin sağ kenar boşluğu (8) sağ tarafı 16'ya tamamlar

        Control solAlan;
        if (sol is [{ Dock: DockStyle.Fill } dolgu]) solAlan = dolgu;
        else
        {
            solAlan = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, BackColor = Color.Transparent };
            solAlan.Controls.AddRange(sol);
        }
        var sagAkis = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, FlowDirection = FlowDirection.RightToLeft, WrapContents = false,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Color.Transparent
        };
        sagAkis.Controls.AddRange(sag);
        cubuk.Controls.Add(solAlan);
        cubuk.Controls.Add(sagAkis);
        return cubuk;
    }
}
