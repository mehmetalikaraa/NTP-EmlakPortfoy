using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;
using Emlak.WinForms.Core.Bicim;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Altyapi;

/// <summary>Modüller arasında ortak küçük arayüz kurucuları (grid, araç çubuğu, seçenek kutusu). Statik, durumsuz.</summary>
public static class UiYardimcisi
{
    public static readonly Color DurumYesil = Color.FromArgb(232, 245, 233);
    public static readonly Color DurumGri = Color.FromArgb(238, 238, 238);
    public static readonly Color DurumSari = Color.FromArgb(255, 248, 225);
    public static readonly Color DurumKirmizi = Color.FromArgb(253, 236, 234);

    // ---------- Grid ----------

    /// <summary>Salt okunur, filtre satırı ve bul paneli açık, gruplamaya uygun bir GridControl+GridView çifti kurar.</summary>
    public static GridControl GridOlustur(out GridView view, bool cokluSecim = false)
    {
        var grid = new GridControl { Dock = DockStyle.Fill };
        view = new GridView(grid);
        grid.MainView = view;
        grid.ViewCollection.Add(view);

        view.OptionsBehavior.Editable = false;
        view.OptionsBehavior.AutoPopulateColumns = false;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowAutoFilterRow = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DevExpress.Utils.DefaultBoolean.False;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsView.EnableAppearanceEvenRow = false;
        view.OptionsFind.AlwaysVisible = true;
        view.OptionsFind.ShowCloseButton = false;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        GridGorunumuUygula(view);
        if (cokluSecim)
        {
            view.OptionsSelection.MultiSelect = true;
            view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        }
        return grid;
    }

    /// <summary>
    /// Tüm gridlerde ortak modern görünüm: ferah satırlar, hafif başlık, teal odak satırı.
    /// Grid satır yüksekliğini yalnızca AutoScaleMode zincirinden büyütür (burada kullanılmıyor); bu yüzden ölçek elle verilir.
    /// </summary>
    public static void GridGorunumuUygula(GridView view)
    {
        view.RowHeight = Tasarim.Olcek(40);
        view.ColumnPanelRowHeight = Tasarim.Olcek(40);
        view.Appearance.HeaderPanel.BackColor = Color.FromArgb(248, 250, 252);
        view.Appearance.HeaderPanel.ForeColor = Tasarim.YaziSoluk;
        view.Appearance.HeaderPanel.Font = Tasarim.Yari(9.5f);
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;
        view.Appearance.Row.Font = Tasarim.Font(10f);
        view.Appearance.Row.ForeColor = Tasarim.Yazi;
        view.Appearance.Row.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        view.Appearance.Row.Options.UseFont = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseTextOptions = true;
        view.Appearance.FocusedRow.BackColor = Tasarim.BirincilAcik;
        view.Appearance.FocusedRow.ForeColor = Tasarim.Yazi;
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.HideSelectionRow.BackColor = Color.FromArgb(240, 247, 246);
        view.Appearance.HideSelectionRow.ForeColor = Tasarim.Yazi;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;
        view.Appearance.HorzLine.BackColor = Color.FromArgb(238, 242, 246);
        view.Appearance.HorzLine.Options.UseBackColor = true;
        view.Appearance.FooterPanel.Font = Tasarim.Yari(9.5f);
        view.Appearance.FooterPanel.ForeColor = Tasarim.YaziSoluk;
        view.Appearance.FooterPanel.Options.UseFont = true;
        view.Appearance.FooterPanel.Options.UseForeColor = true;
    }

    /// <summary>Grid'e sütun ekler. alan: satır modelindeki özellik adı.</summary>
    public static GridColumn Kolon(GridView view, string alan, string baslik, int genislik = 100)
    {
        var c = view.Columns.AddVisible(alan);
        c.Caption = baslik;
        c.Width = genislik;
        return c;
    }

    /// <summary>Fiyat her listede ilan kartındaki gibi teal ve kalın yazılır.</summary>
    public static void FiyatGorunumu(GridColumn c)
    {
        c.AppearanceCell.ForeColor = Tasarim.Birincil;
        c.AppearanceCell.Font = Tasarim.Font(10f, FontStyle.Bold);
    }

    public static GridColumn ParaKolonu(GridView view, string alan, string baslik, int genislik = 110)
    {
        var c = Kolon(view, alan, baslik, genislik);
        c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        c.DisplayFormat.FormatString = "N0";
        FiyatGorunumu(c);
        return c;
    }

    public static GridColumn TarihKolonu(GridView view, string alan, string baslik, string bicim = "dd.MM.yyyy HH:mm", int genislik = 120)
    {
        var c = Kolon(view, alan, baslik, genislik);
        c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.DateTime;
        c.DisplayFormat.FormatString = bicim;
        return c;
    }

    /// <summary>0-100 değerini ilerleme çubuğu olarak gösteren sütun (RepositoryItem kullanımı).</summary>
    public static GridColumn YuzdeCubuguKolonu(GridControl grid, GridView view, string alan, string baslik, int genislik = 120)
    {
        var cubuk = new RepositoryItemProgressBar { Minimum = 0, Maximum = 100, ShowTitle = true, PercentView = false };
        grid.RepositoryItems.Add(cubuk);
        var c = Kolon(view, alan, baslik, genislik);
        c.ColumnEdit = cubuk;
        return c;
    }

    /// <summary>Altbilgide kayıt sayısını gösterir.</summary>
    public static void KayitSayisiGoster(GridView view, GridColumn kolon)
    {
        view.OptionsView.ShowFooter = true;
        kolon.Summary.Add(DevExpress.Data.SummaryItemType.Count, kolon.FieldName, "Toplam: {0}");
    }

    /// <summary>Satır arka planını belirleyen kural bildirir. Kural null dönerse varsayılan görünüm korunur.</summary>
    public static void SatirRengi<TSatir>(GridView view, Func<TSatir, Color?> kural) where TSatir : class
    {
        view.RowStyle += (s, e) =>
        {
            if (e.RowHandle < 0) return;
            if (view.GetRow(e.RowHandle) is TSatir satir && kural(satir) is { } renk)
            {
                e.Appearance.BackColor = renk;
                e.HighPriority = true;
            }
        };
    }

    /// <summary>
    /// Grid boşken ortada ikon + kısa metin gösterir. Kayıt var ama gridin kendi araması/filtresi hepsini gizliyorsa
    /// "Aramaya uyan kayıt yok." yazılır. Veri henüz yüklenmediyse (DataSource null) bir şey çizilmez.
    /// </summary>
    public static void BosDurum(GridView view, string mesaj, string? glif = null) => BosDurum(view, () => mesaj, glif);

    /// <summary>Metni duruma göre değişen boş durum (ör. ekranın kendi filtreleri uygulanmışken farklı metin).</summary>
    public static void BosDurum(GridView view, Func<string> mesaj, string? glif = null)
    {
        view.CustomDrawEmptyForeground += (_, e) =>
        {
            if (view.DataRowCount > 0 || view.GridControl?.DataSource is not { } kaynak) return;
            var gizlenen = kaynak is System.Collections.ICollection { Count: > 0 };
            Tasarim.BosDurumCiz(e.Graphics, e.Bounds, gizlenen ? "Aramaya uyan kayıt yok." : mesaj(), gizlenen ? Tasarim.IkAra : glif);
            e.Handled = true;
        };
    }

    public static T? Secili<T>(GridView view) where T : class => view.GetFocusedRow() as T;

    /// <summary>Yenilemelerde odak kaybolmasın diye kullanılan gizli Id sütunu.</summary>
    public static GridColumn GizliIdKolonu(GridView view)
    {
        var c = view.Columns.AddVisible("Id");
        c.Caption = "Id";
        c.Visible = false;
        return c;
    }

    /// <summary>Veri yenilendikten sonra, Id'si verilen satıra odaklanır (bulunamazsa ilk satır).</summary>
    public static void IdyeOdaklan(GridView view, int? id)
    {
        if (id is not { } v) return;
        var handle = view.LocateByValue("Id", v);
        if (handle != GridControl.InvalidRowHandle) view.FocusedRowHandle = handle;
    }

    /// <summary>Yalnızca bir veri satırına çift tıklanınca (başlıkta değil) eylemi çalıştırır.</summary>
    public static void SatirCiftTiklama(GridView view, Func<Task> eylem)
    {
        view.DoubleClick += async (_, _) =>
        {
            var vurus = view.CalcHitInfo(view.GridControl.PointToClient(Control.MousePosition));
            if (vurus.InRow) await eylem();
        };
    }

    /// <summary>Satıra tek tıklama (ya da Enter) eylemi çalıştırır; tıklanabildiği belli olsun diye satırların üzerinde el imleci çıkar.</summary>
    public static void SatirTiklama(GridView view, Func<Task> eylem)
    {
        view.RowClick += async (_, e) =>
        {
            if (e.Button != MouseButtons.Left || e.Clicks != 1 || e.RowHandle < 0) return;
            view.FocusedRowHandle = e.RowHandle;
            await eylem();
        };
        view.KeyDown += async (_, e) =>
        {
            if (e.KeyCode != Keys.Enter || view.FocusedRowHandle < 0) return;
            e.Handled = true;
            await eylem();
        };
        var elImleci = false;
        view.MouseMove += (_, e) =>
        {
            var satirda = view.CalcHitInfo(e.Location) is { InRow: true, RowHandle: >= 0 };
            if (satirda == elImleci) return;
            elImleci = satirda;
            view.GridControl.Cursor = satirda ? Cursors.Hand : Cursors.Default;
        };
    }

    /// <summary>Çoklu seçimdeki (onay kutulu) satırları tür güvenli döndürür.</summary>
    public static List<T> SeciliSatirlar<T>(GridView view) where T : class
    {
        var sonuc = new List<T>();
        foreach (var h in view.GetSelectedRows())
            if (h >= 0 && view.GetRow(h) is T satir) sonuc.Add(satir);
        return sonuc;
    }

    // ---------- Araç çubuğu ----------

    /// <summary>Üstte duran, düğmelerden oluşan araç çubuğu. "Yeni…" ile başlayan düğme vurgulu (teal) çizilir.</summary>
    public static Panel AracCubugu(params (string Metin, Func<Task> Eylem)[] dugmeler)
    {
        var akis = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };
        foreach (var (metin, eylem) in dugmeler)
            akis.Controls.Add(Dugme(metin, eylem, 0, metin.StartsWith("Yeni ", StringComparison.Ordinal)));
        var panel = new Panel
        {
            Dock = DockStyle.Top,
            Height = Tasarim.Olcek(54),
            BackColor = Color.Transparent,
            Padding = Tasarim.Olcek(new Padding(0, 4, 0, 10))
        };
        panel.Controls.Add(akis);
        return panel;
    }

    /// <summary>Araç çubuğuna ek kontrol (filtre kutusu gibi) eklemek için panelin içindeki akış paneli.</summary>
    public static FlowLayoutPanel AkisPaneli(Panel aracCubugu) => (FlowLayoutPanel)aracCubugu.Controls[0];

    private static string? DugmeIkonu(string metin)
    {
        var ilk = metin.Split(' ', 2)[0].TrimEnd('…');
        return ilk switch
        {
            "Yeni" => Tasarim.IkArti,
            "Düzenle" => Tasarim.IkDuzenle,
            "Sil" => Tasarim.IkSil,
            "Yenile" => Tasarim.IkYenile,
            "Detay" => Tasarim.IkGoz,
            "Fotoğraflar" or "Fotoğraf" => Tasarim.IkResim,
            "İlan" => Tasarim.IkKopyala,
            "Randevu" => Tasarim.IkTakvim,
            "Müşteri" or "Portföy" => Tasarim.IkBelge,
            _ => null
        };
    }

    /// <summary>Ortak stilde düğme. genislik %100 ekrana göre pikseldir (içeride ölçeklenir); 0 ise metne göre hesaplanır.</summary>
    public static SimpleButton Dugme(string metin, Func<Task> eylem, int genislik = 0, bool birincil = false)
    {
        var d = new SimpleButton { Text = metin, Height = Tasarim.Olcek(36), Margin = Tasarim.Olcek(new Padding(0, 0, 8, 0)) };
        var ikon = DugmeIkonu(metin);
        d.Width = genislik > 0
            ? Tasarim.Olcek(genislik)
            : Math.Max(Tasarim.Olcek(96), TextRenderer.MeasureText(metin, Tasarim.Yari(10f)).Width + Tasarim.Olcek(ikon is null ? 34 : 54));
        DugmeStili(d, birincil, ikon);
        // async void yalnızca olay işleyicide kabul edilir; hata yönetimi eylemin içindeki sarmalayıcıdadır.
        d.Click += async (_, _) => await eylem();
        return d;
    }

    /// <summary>Düz (flat) düğme: vurgulu olan teal dolgulu, diğerleri beyaz zeminli ince kenarlı.</summary>
    public static void DugmeStili(SimpleButton d, bool birincil, string? ikon = null)
    {
        d.LookAndFeel.UseDefaultLookAndFeel = false;
        d.LookAndFeel.Style = DevExpress.LookAndFeel.LookAndFeelStyle.UltraFlat;
        d.Cursor = Cursors.Hand;
        var zemin = birincil ? Tasarim.Birincil : Color.White;
        var yazi = birincil ? Color.White : Tasarim.Yazi;
        var ust = birincil ? Tasarim.BirincilKoyu : Tasarim.BirincilAcik;
        foreach (var a in new[] { d.Appearance, d.AppearanceHovered, d.AppearancePressed, d.AppearanceDisabled })
        {
            a.Font = Tasarim.Yari(10f);
            a.Options.UseFont = true;
            a.Options.UseBackColor = true;
            a.Options.UseForeColor = true;
            a.Options.UseBorderColor = true;
            a.BackColor = zemin;
            a.ForeColor = yazi;
            a.BorderColor = birincil ? Tasarim.Birincil : Tasarim.DugmeKenari;
        }
        d.AppearanceHovered.BackColor = ust;
        d.AppearanceHovered.ForeColor = birincil ? Color.White : Tasarim.BirincilKoyu;
        d.AppearanceHovered.BorderColor = birincil ? Tasarim.BirincilKoyu : Tasarim.Birincil;
        d.AppearancePressed.BackColor = birincil ? Tasarim.BirincilKoyu : Tasarim.BirincilBasili;
        d.AppearanceDisabled.BackColor = Color.FromArgb(241, 245, 249);
        d.AppearanceDisabled.ForeColor = Tasarim.Soluk;
        if (ikon is not null)
        {
            d.ImageOptions.Image = Tasarim.IkonResmi(ikon, Tasarim.Olcek(18), birincil ? Color.White : Tasarim.Birincil);
            d.ImageOptions.ImageToTextAlignment = DevExpress.XtraEditors.ImageAlignToText.LeftCenter;
        }
    }

    // ---------- Seçenek kutuları ----------

    public static ComboBoxEdit SecenekKutusu<T>(IEnumerable<Secenek<T>> secenekler, int baslangicIndeksi = 0)
    {
        var kutu = new ComboBoxEdit();
        kutu.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        kutu.Properties.Items.AddRange(secenekler.Cast<object>().ToArray());
        if (kutu.Properties.Items.Count > 0) kutu.SelectedIndex = Math.Clamp(baslangicIndeksi, 0, kutu.Properties.Items.Count - 1);
        return kutu;
    }

    public static T SecimOku<T>(ComboBoxEdit kutu) =>
        kutu.SelectedItem is Secenek<T> s ? s.Deger : default!;

    public static void SecimAyarla<T>(ComboBoxEdit kutu, T deger)
    {
        for (int i = 0; i < kutu.Properties.Items.Count; i++)
            if (kutu.Properties.Items[i] is Secenek<T> s && EqualityComparer<T>.Default.Equals(s.Deger, deger))
            {
                kutu.SelectedIndex = i;
                return;
            }
    }

    /// <summary>Etiket (ve opsiyonel ayraç) içeren, tek satırlık bilgi etiketi.</summary>
    public static LabelControl Bilgi(string metin, bool uyari = false)
    {
        var e = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.Vertical, Dock = DockStyle.Top };
        if (uyari) e.Appearance.ForeColor = Tasarim.Uyari;
        return e;
    }

    // ---------- Dosya ----------

    /// <summary>Dosyayı varsayılan uygulamayla açar (hatalar sessizce yutulmaz; çağıran yakalar).</summary>
    public static void DosyaAc(string yol) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(yol) { UseShellExecute = true });
}
