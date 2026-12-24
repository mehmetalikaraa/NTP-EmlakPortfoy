using System.Drawing.Drawing2D;
using DevExpress.XtraEditors;
using Emlak.Data.Hatalar;
using Emlak.Data.YapayZeka;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Ai;

/// <summary>
/// "Sohbet" sekmesi: "Bugün kimi aramalıyım?" gibi soruları emlakçının güncel kayıtlarına dayanarak yanıtlar.
/// Telefon numaraları yapay zekaya gönderilmez; yanıttaki kişi kodlarının yerine burada eklenir.
/// </summary>
public sealed class SohbetSekmesi : XtraUserControl
{
    private static readonly string[] OrnekSorular =
    {
        "Bugün kimi aramalıyım?",
        "Bugünkü programım ne?",
        "Hangi ilanım ilgi görüp randevu almıyor?",
        "Bu ay ne kadar kazandım?"
    };

    private readonly UygulamaBaglami _baglam;
    private readonly List<SohbetMesaji> _gecmis = new();
    private readonly Panel _akis = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
    private readonly FlowLayoutPanel _ornekler = new() { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(48), FlowDirection = FlowDirection.LeftToRight, BackColor = Color.White, Padding = Tasarim.Olcek(new Padding(0, 6, 0, 0)) };
    private readonly TextEdit _soru = new() { Dock = DockStyle.Fill };
    private readonly SimpleButton _gonder;
    private readonly SimpleButton _temizle;
    private CancellationTokenSource? _istek;

    public SohbetSekmesi(UygulamaBaglami baglam)
    {
        _baglam = baglam;
        Dock = DockStyle.Fill;

        _soru.Properties.NullValuePrompt = "Kayıtlarınız hakkında bir soru yazın…";
        _soru.Properties.NullValuePromptShowForEmptyValue = true;
        _soru.Properties.MaxLength = 1000;
        _soru.Properties.Appearance.Font = Tasarim.Font(11f);
        _soru.Properties.Appearance.Options.UseFont = true;
        _soru.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = e.SuppressKeyPress = true;
            await SorAsync(_soru.Text);
        };

        _gonder = UiYardimcisi.Dugme("Gönder", () => SorAsync(_soru.Text), 100, birincil: true);
        _temizle = UiYardimcisi.Dugme("Temizle", TemizleAsync, 100);
        foreach (var soru in OrnekSorular) _ornekler.Controls.Add(UiYardimcisi.Dugme(soru, () => SorAsync(soru)));

        var giris = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(48), ColumnCount = 3, RowCount = 1, BackColor = Color.White, Padding = Tasarim.Olcek(new Padding(0, 6, 0, 0)) };
        giris.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        giris.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        giris.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _soru.Margin = Tasarim.Olcek(new Padding(0, 4, 8, 0));
        giris.Controls.Add(_soru, 0, 0);
        giris.Controls.Add(_gonder, 1, 0);
        giris.Controls.Add(_temizle, 2, 0);

        var kart = new KartPaneli { Dock = DockStyle.Fill };
        kart.Controls.Add(_akis);
        kart.Controls.Add(_ornekler);
        kart.Controls.Add(giris);
        _akis.BringToFront();
        Controls.Add(kart);

        _akis.Resize += (_, _) => Yerlestir();
        Karsila();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _istek?.Cancel();
        base.Dispose(disposing);
    }

    private void Karsila() => BalonEkle(_baglam.Ai.Etkin
        ? "Merhaba! Müşterileriniz, randevularınız, ilanlarınız ve kazancınız hakkında soru sorabilirsiniz."
        : _baglam.Ai.DurumMetni, benden: false);

    private async Task SorAsync(string metin)
    {
        var soru = metin.Trim();
        if (soru.Length == 0 || _istek is not null) return;
        if (!_baglam.Ai.Etkin) { _baglam.Mesajlar.Bilgi(_baglam.Ai.DurumMetni); return; }

        using var istek = new CancellationTokenSource();
        _istek = istek;
        Bekle(true);
        BalonEkle(soru, benden: true);
        var bekleyen = BalonEkle("Yanıt hazırlanıyor…", benden: false);
        _soru.Text = "";
        string? hata = null;
        try
        {
            // Özet her soruda yeniden okunur; az önce eklenen kayıt da yanıta girer.
            var veri = await _baglam.Servisler.CalistirAsync((k, ct) => new SohbetVerisiToplayici(k.Db).ToplaAsync(ct), istek.Token);
            var yanit = await _baglam.Ai.SohbetYanitlaAsync(_gecmis, soru, veri.Metin, istek.Token);
            if (istek.IsCancellationRequested || IsDisposed) return;
            _gecmis.Add(new SohbetMesaji(SohbetRolu.Kullanici, soru));
            _gecmis.Add(new SohbetMesaji(SohbetRolu.Asistan, yanit));
            bekleyen.MetinAyarla(veri.YanitiCoz(yanit));
        }
        catch (Exception) when (istek.IsCancellationRequested) { return; }
        catch (EmlakHatasi e) { hata = e.Message; }
        catch (Exception e) { hata = HataCevirici.Cevir(e); }
        finally
        {
            if (ReferenceEquals(_istek, istek))
            {
                _istek = null;
                if (!IsDisposed) Bekle(false);
            }
        }
        if (IsDisposed) return;
        if (hata is not null)
        {
            bekleyen.MetinAyarla("Yanıt alınamadı: " + hata);
            _soru.Text = soru;
        }
        Yerlestir();
        SonaKaydir();
        _soru.Focus();
    }

    /// <summary>Sohbeti siler; süren istek varsa iptal eder.</summary>
    private Task TemizleAsync()
    {
        _istek?.Cancel();
        _istek = null;
        _gecmis.Clear();
        foreach (var b in _akis.Controls.OfType<SohbetBalonu>().ToList()) b.Dispose();
        Bekle(false);
        Karsila();
        _soru.Focus();
        return Task.CompletedTask;
    }

    private void Bekle(bool bekliyor)
    {
        _gonder.Enabled = _ornekler.Enabled = !bekliyor;
    }

    private SohbetBalonu BalonEkle(string metin, bool benden)
    {
        var b = new SohbetBalonu(metin, benden);
        _akis.Controls.Add(b);
        Yerlestir();
        SonaKaydir();
        return b;
    }

    /// <summary>Balonları alt alta dizer: danışmanınkiler sağda, asistanınkiler solda.</summary>
    private void Yerlestir()
    {
        // Kaydırma çubuğunun yeri hep ayrılır; çubuk belirince yatay kaydırma oluşmaz.
        var genislik = _akis.Width - SystemInformation.VerticalScrollBarWidth;
        if (genislik < Tasarim.Olcek(80)) return;
        _akis.SuspendLayout();
        var y = Tasarim.Olcek(8) + _akis.AutoScrollPosition.Y;
        foreach (var b in _akis.Controls.OfType<SohbetBalonu>())
        {
            b.Olc(Math.Min(Tasarim.Olcek(720), genislik * 3 / 4));
            b.Location = new Point(b.Benden ? genislik - b.Width - Tasarim.Olcek(12) : Tasarim.Olcek(4), y);
            y += b.Height + Tasarim.Olcek(10);
        }
        _akis.ResumeLayout();
    }

    private void SonaKaydir()
    {
        if (_akis.Controls.Count > 0) _akis.ScrollControlIntoView(_akis.Controls[^1]);
    }
}

/// <summary>Yuvarlak köşeli tek bir sohbet balonu; sağ tıkla metni kopyalanır.</summary>
internal sealed class SohbetBalonu : Control
{
    private static readonly int Ic = Tasarim.Olcek(12);
    private const TextFormatFlags Bicim = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
    private static readonly Color AsistanZemin = Color.FromArgb(241, 245, 249);
    private string _metin;

    public SohbetBalonu(string metin, bool benden)
    {
        _metin = metin;
        Benden = benden;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        BackColor = Color.White;
        AccessibleName = metin;
        ContextMenuStrip = new ContextMenuStrip();
        ContextMenuStrip.Items.Add("Kopyala", null, (_, _) =>
        {
            try { Clipboard.SetText(_metin); }
            catch (System.Runtime.InteropServices.ExternalException) { /* pano meşgul */ }
        });
    }

    public bool Benden { get; }

    public void MetinAyarla(string metin) { _metin = metin; AccessibleName = metin; Invalidate(); }

    public void Olc(int enCok)
    {
        var b = TextRenderer.MeasureText(_metin, Tasarim.Font(10.5f), new Size(enCok - 2 * Ic, int.MaxValue), Bicim);
        Size = new Size(b.Width + 2 * Ic + 2, b.Height + 2 * Ic);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var yol = Tasarim.Yuvarlak(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Tasarim.Olcek(12f)))
        using (var f = new SolidBrush(Benden ? Tasarim.Birincil : AsistanZemin))
            g.FillPath(f, yol);
        TextRenderer.DrawText(g, _metin, Tasarim.Font(10.5f), new Rectangle(Ic, Ic, Width - 2 * Ic, Height - 2 * Ic), Benden ? Color.White : Tasarim.Yazi, Bicim);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ContextMenuStrip?.Dispose();
        base.Dispose(disposing);
    }
}
