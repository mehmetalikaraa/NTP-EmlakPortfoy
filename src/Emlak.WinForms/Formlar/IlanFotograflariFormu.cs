using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using Emlak.Data.Models;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Bir ilanın fotoğraflarını listeler, önizler, ekler ve siler. Dosyalar DosyaDepolama kökünde, kayıtlar ilan_fotograflari tablosundadır.</summary>
public sealed class IlanFotograflariFormu : XtraForm
{
    private sealed record FotoOge(int Id, string Ad, IlanFotografi Foto);

    private readonly UygulamaBaglami _baglam;
    private readonly int _ilanId;
    private readonly ListBoxControl _liste = new() { Dock = DockStyle.Left, Width = 240, DisplayMember = nameof(FotoOge.Ad) };
    private readonly PictureEdit _onizleme = new() { Dock = DockStyle.Fill };
    private readonly LabelControl _bilgi = new() { Dock = DockStyle.Top, AutoSizeMode = LabelAutoSizeMode.Vertical };

    private int _listeIstegi, _onizlemeIstegi; // geç gelen eski sonuç yenisini ezmesin
    private bool _kapandi;

    /// <summary>Pencere açıkken fotoğraf eklendi/silindi ise true (çağıran listeyi yeniler).</summary>
    public bool Degisti { get; private set; }

    public IlanFotograflariFormu(UygulamaBaglami baglam, int ilanId, string ilanBaslik)
    {
        _baglam = baglam;
        _ilanId = ilanId;

        Text = $"Fotoğraflar - {ilanBaslik}";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(900, 560);
        MinimizeBox = false;
        ShowInTaskbar = false;

        _onizleme.Properties.SizeMode = PictureSizeMode.Zoom;
        _onizleme.Properties.ShowMenu = false;
        _onizleme.Properties.NullText = "Önizleme için listeden bir fotoğraf seçin";
        _liste.SelectedIndexChanged += (_, _) => _ = OnizlemeGosterAsync();

        var ekle = UiYardimcisi.Dugme("Fotoğraf ekle…", EkleAsync, 150);
        var sil = UiYardimcisi.Dugme("Seçileni sil", SilAsync, 130);
        var kapat = new SimpleButton { Text = "Kapat", Width = 100, Height = 32, DialogResult = DialogResult.OK };

        var akis = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, BackColor = Color.Transparent };
        akis.Controls.Add(ekle);
        akis.Controls.Add(sil);
        akis.Controls.Add(kapat);
        var alt = new PanelControl { Dock = DockStyle.Bottom, Height = 52, BorderStyle = BorderStyles.NoBorder, Padding = new Padding(12, 8, 12, 8) };
        alt.Controls.Add(akis);

        Controls.Add(_onizleme);
        Controls.Add(_liste);
        Controls.Add(_bilgi);
        Controls.Add(alt);
        _onizleme.BringToFront();
        AcceptButton = kapat;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await ListeyiYenileAsync();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _kapandi = true;
        OnizlemeTemizle();
        base.OnFormClosed(e);
    }

    private async Task ListeyiYenileAsync()
    {
        var istek = ++_listeIstegi;
        try
        {
            var ilan = await _baglam.Servisler.CalistirAsync((k, ct) => k.Ilanlar.GetirAsync(_ilanId, ct));
            if (istek != _listeIstegi || _kapandi || IsDisposed) return;
            var ogeler = ilan.Fotograflar.OrderBy(f => f.Sira).ThenBy(f => f.Id)
                .Select((f, i) => new FotoOge(f.Id, $"{i + 1}. {Path.GetFileName(f.DosyaYolu)}", f)).ToList();
            _liste.DataSource = ogeler;
            if (ogeler.Count > 0) _liste.SelectedIndex = 0;
            _ = OnizlemeGosterAsync();
        }
        catch (Exception e)
        {
            if (_kapandi || IsDisposed) return;
            _baglam.Mesajlar.Hata(HataCevirici.Cevir(e));
        }
    }

    private void OnizlemeTemizle()
    {
        var eski = _onizleme.Image;
        _onizleme.Image = null;
        eski?.Dispose();
    }

    /// <summary>Seçili fotoğrafı arka planda (gerekirse veritabanından indirerek) açar; liste bu sırada kullanılabilir kalır.</summary>
    private async Task OnizlemeGosterAsync()
    {
        var istek = ++_onizlemeIstegi;
        OnizlemeTemizle();
        var adet = _liste.ItemCount;
        var bilgi = adet == 0
            ? "Bu ilanın henüz fotoğrafı yok. JPEG, PNG veya WebP ekleyebilirsiniz (en çok 5 MB)."
            : $"{adet} fotoğraf. Önizleme için listeden seçin.";
        if (_liste.SelectedItem is not FotoOge oge) { _bilgi.Text = bilgi; return; }
        _bilgi.Text = $"{adet} fotoğraf. Fotoğraf yükleniyor…";

        Image? resim = null;
        try
        {
            // WebP, GDI+ tarafından çözülemeyebilir; o zaman null döner.
            resim = await Task.Run(() => istek == Volatile.Read(ref _onizlemeIstegi) ? Gorseller.Yukle(_baglam.Fotograflar.TamYol(oge.Foto)) : null);
        }
        catch (Exception) { /* indirilemedi: aşağıda bildirilir */ }

        if (istek != _onizlemeIstegi || _kapandi || IsDisposed)
        {
            resim?.Dispose();
            return;
        }
        _onizleme.Image = resim;
        _bilgi.Text = resim is not null
            ? bilgi
            : "Bu fotoğraf için önizleme gösterilemiyor (biçim desteklenmiyor ya da dosya bulunamadı).";
    }

    private async Task EkleAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "İlan fotoğrafı seç",
            Filter = "Görseller (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var hatalar = new List<string>();
        UseWaitCursor = true;
        try
        {
            foreach (var dosya in dlg.FileNames)
            {
                try
                {
                    await _baglam.Servisler.CalistirAsync((k, ct) => _baglam.Fotograflar.EkleAsync(k.Db, _ilanId, dosya, ct));
                    Degisti = true;
                }
                catch (Exception e)
                {
                    hatalar.Add($"{Path.GetFileName(dosya)}: {HataCevirici.Cevir(e)}");
                }
            }
        }
        finally { UseWaitCursor = false; }

        if (hatalar.Count > 0) _baglam.Mesajlar.Uyari(string.Join(Environment.NewLine, hatalar), "Bazı fotoğraflar eklenemedi");
        await ListeyiYenileAsync();
    }

    private async Task SilAsync()
    {
        if (_liste.SelectedItem is not FotoOge oge)
        {
            _baglam.Mesajlar.Bilgi("Silinecek fotoğrafı listeden seçin.");
            return;
        }
        if (!_baglam.Mesajlar.Onay($"{oge.Ad} silinsin mi?")) return;
        try
        {
            await _baglam.Servisler.CalistirAsync((k, ct) => _baglam.Fotograflar.SilAsync(k.Db, oge.Id, ct));
            Degisti = true;
        }
        catch (Exception e)
        {
            _baglam.Mesajlar.Hata(HataCevirici.Cevir(e));
        }
        await ListeyiYenileAsync();
    }
}
