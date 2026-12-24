using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.Data.Services;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Formlar;

/// <summary>Bir müşteriyle yapılan görüşmeler: üstte hızlı ekleme (tür, not, sonraki arama), altta yeniden eskiye geçmiş.</summary>
public sealed class GorusmeGecmisiFormu : XtraForm
{
    private static readonly GorusmeTuru[] Turler = Enum.GetValues<GorusmeTuru>();

    private readonly UygulamaBaglami _baglam;
    private readonly int _musteriId;
    private readonly SegmentSecici _tur = new(Turler.Select(GorusmeSatiri.TurEtiketi).ToArray());
    private readonly MemoEdit _not = new() { Dock = DockStyle.Fill };
    private readonly DateEdit _sonraki = new() { Width = Tasarim.Olcek(170), Margin = Tasarim.Olcek(new Padding(0, 4, 16, 0)) };
    private readonly GridControl _grid;
    private readonly GridView _view;
    private bool _mesgul;

    public GorusmeGecmisiFormu(UygulamaBaglami baglam, int musteriId, string musteriAdi)
    {
        _baglam = baglam;
        _musteriId = musteriId;
        Text = $"Görüşmeler - {musteriAdi}";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = Tasarim.Olcek(new Size(760, 640));
        MinimumSize = Tasarim.Olcek(new Size(640, 480));
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Tasarim.Zemin;
        Padding = Tasarim.Olcek(new Padding(16));

        _not.Properties.MaxLength = 2000;
        _not.Properties.NullValuePrompt = "Ne konuşuldu?";
        _not.Properties.NullValuePromptShowForEmptyValue = true;
        _sonraki.Properties.NullValuePrompt = "Sonraki arama günü";
        _sonraki.Properties.NullValuePromptShowForEmptyValue = true;
        _sonraki.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;
        _sonraki.Properties.MinValue = Zaman.YerelDen(DateTime.UtcNow).Date;
        _sonraki.EditValue = null;

        var turSatiri = new Panel { Dock = DockStyle.Top, Height = Tasarim.Olcek(48), BackColor = Color.White };
        turSatiri.Controls.Add(_tur);
        var altSatir = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(48), Padding = Tasarim.Olcek(new Padding(0, 8, 0, 0)), WrapContents = false, BackColor = Color.White };
        altSatir.Controls.Add(_sonraki);
        altSatir.Controls.Add(UiYardimcisi.Dugme("Görüşmeyi ekle", EkleAsync, 150, birincil: true));
        var ekleKarti = new KartPaneli("Yeni görüşme") { Dock = DockStyle.Top, Height = Tasarim.Olcek(246) };
        ekleKarti.Controls.Add(_not);
        ekleKarti.Controls.Add(turSatiri);
        ekleKarti.Controls.Add(altSatir);
        _not.BringToFront();

        _grid = UiYardimcisi.GridOlustur(out _view);
        _view.OptionsFind.AlwaysVisible = false;
        _view.OptionsView.RowAutoHeight = true;
        UiYardimcisi.GizliIdKolonu(_view);
        UiYardimcisi.BosDurum(_view, "Henüz görüşme kaydı yok. Yukarıdan ekleyebilirsiniz.", Tasarim.IkTelefon);
        UiYardimcisi.TarihKolonu(_view, nameof(GorusmeSatiri.Tarih), "Tarih", genislik: 120);
        UiYardimcisi.Kolon(_view, nameof(GorusmeSatiri.Tur), "Tür", 70);
        var memo = new RepositoryItemMemoEdit { WordWrap = true };
        _grid.RepositoryItems.Add(memo);
        UiYardimcisi.Kolon(_view, nameof(GorusmeSatiri.Not), "Not", 330).ColumnEdit = memo;
        UiYardimcisi.Kolon(_view, nameof(GorusmeSatiri.SonrakiArama), "Sonraki arama", 110);
        UiYardimcisi.SatirRengi<GorusmeSatiri>(_view, s => s.HatirlatmaAcik ? UiYardimcisi.DurumSari : null);

        var arac = UiYardimcisi.AracCubugu(("Arama yapıldı", TamamlaAsync), ("Sil", SilAsync));
        arac.Dock = DockStyle.Bottom;
        var gecmis = new KartPaneli("Geçmiş") { Dock = DockStyle.Fill };
        gecmis.Controls.Add(_grid);
        gecmis.Controls.Add(arac);
        _grid.BringToFront();

        Controls.Add(gecmis);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = Tasarim.Olcek(12), BackColor = Tasarim.Zemin });
        Controls.Add(ekleKarti);
        gecmis.BringToFront();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        await CalistirAsync(() => Task.CompletedTask);
    }

    private async Task YukleAsync()
    {
        var liste = await _baglam.Servisler.CalistirAsync((k, ct) => k.Gorusmeler.ListeleAsync(_musteriId, ct));
        if (IsDisposed) return;
        _grid.DataSource = liste.Select(g => new GorusmeSatiri(g.ToDto())).ToList();
    }

    /// <summary>İşlemi yapıp listeyi tazeler; sürerken gelen ikinci tıklama yok sayılır.</summary>
    private async Task<bool> CalistirAsync(Func<Task> islem)
    {
        if (_mesgul) return false;
        _mesgul = true;
        UseWaitCursor = true;
        try
        {
            await islem();
            await YukleAsync();
            return true;
        }
        catch (Exception e)
        {
            if (!IsDisposed) _baglam.Mesajlar.Uyari(HataCevirici.Cevir(e));
            return false;
        }
        finally
        {
            _mesgul = false;
            if (!IsDisposed) UseWaitCursor = false;
        }
    }

    private async Task EkleAsync()
    {
        var dto = new GorusmeKaydetDto
        {
            Tur = Turler[_tur.SeciliIndeks],
            Not = _not.Text,
            SonrakiArama = _sonraki.EditValue is DateTime gun ? DateOnly.FromDateTime(gun) : null
        };
        await CalistirAsync(async () =>
        {
            await _baglam.Servisler.CalistirAsync((k, ct) => k.Gorusmeler.EkleAsync(_musteriId, dto, ct));
            // Kayıt tamam: liste yenilenemese bile alanlar boşalır ki aynı görüşme ikinci kez eklenmesin.
            if (IsDisposed) return;
            _not.Text = "";
            _sonraki.EditValue = null;
        });
    }

    private GorusmeSatiri? SeciliyiZorunluKil()
    {
        var s = UiYardimcisi.Secili<GorusmeSatiri>(_view);
        if (s is null) _baglam.Mesajlar.Bilgi("Önce listeden bir görüşme seçin.");
        return s;
    }

    private async Task TamamlaAsync()
    {
        if (SeciliyiZorunluKil() is not { } s) return;
        if (!s.HatirlatmaAcik) { _baglam.Mesajlar.Bilgi("Bu görüşmenin bekleyen araması yok."); return; }
        await CalistirAsync(() => _baglam.Servisler.CalistirAsync((k, ct) => k.Gorusmeler.HatirlatmaTamamlaAsync(s.Id, ct)));
    }

    private async Task SilAsync()
    {
        if (SeciliyiZorunluKil() is not { } s) return;
        if (!_baglam.Mesajlar.Onay("Seçili görüşme silinecek. Emin misiniz?", "Silme onayı")) return;
        await CalistirAsync(() => _baglam.Servisler.CalistirAsync((k, ct) => k.Gorusmeler.SilAsync(s.Id, ct)));
    }
}
