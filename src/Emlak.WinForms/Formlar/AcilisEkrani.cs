using Emlak.WinForms.Altyapi;

namespace Emlak.WinForms.Formlar;

/// <summary>
/// Açılış ekranı: veritabanına bağlanılıp şema hazırlanırken logo ve durum satırı gösterir.
/// İş arka planda, pencerenin mesaj döngüsü ana (STA) iş parçacığında çalışır; böylece pencere boyanmaya devam eder
/// ve arayüz nesnelerine başka iş parçacığından dokunulmaz. İş bitince pencere hemen kapanır (yapay bekleme yoktur).
/// </summary>
internal sealed class AcilisEkrani : Form
{
    private const int GolgeStili = 0x00020000; // CS_DROPSHADOW

    private readonly string _durum;
    private readonly Task _is;

    private AcilisEkrani(string durum, Task isGorevi)
    {
        _durum = durum;
        _is = isGorevi;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        AutoScaleMode = AutoScaleMode.None;
        Text = "Emlak Portföy";
        AccessibleDescription = durum;
        Icon = Tasarim.UygulamaSimgesi();
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Tasarim.Kart;
        ClientSize = LogicalToDeviceUnits(new Size(400, 240));
    }

    /// <summary>
    /// İşi arka planda çalıştırır, bitene kadar açılış ekranını gösterir. İşin istisnası, pencere kapandıktan sonra
    /// türü korunarak çağırana fırlatılır.
    /// </summary>
    public static void Calistir(string durum, Func<Task> islem)
    {
        var gorev = Task.Run(islem);
        using (var ekran = new AcilisEkrani(durum, gorev))
            ekran.ShowDialog();
        gorev.GetAwaiter().GetResult();
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ClassStyle |= GolgeStili;
            return p;
        }
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await Task.WhenAny(_is); // hata burada fırlatılmaz; Calistir iletir
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // İş sürerken Alt+F4 ile kapatılırsa ana iş parçacığı penceresiz beklerdi.
        if (e.CloseReason == CloseReason.UserClosing && !_is.IsCompleted) e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        int B(int deger) => LogicalToDeviceUnits(deger);

        using (var kalem = new Pen(Tasarim.Kenar))
            g.DrawRectangle(kalem, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        FormDuzeni.LogoCiz(g, new RectangleF((ClientSize.Width - B(64)) / 2f, B(42), B(64), B(64)));

        const TextFormatFlags orta = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        TextRenderer.DrawText(g, "Emlak Portföy", Tasarim.Font(17f, FontStyle.Bold), new Rectangle(B(16), B(120), ClientSize.Width - B(32), B(36)), Tasarim.Yazi, orta);
        TextRenderer.DrawText(g, _durum, Tasarim.Font(9.75f), new Rectangle(B(16), B(164), ClientSize.Width - B(32), B(24)), Tasarim.YaziSoluk, orta);
    }
}
