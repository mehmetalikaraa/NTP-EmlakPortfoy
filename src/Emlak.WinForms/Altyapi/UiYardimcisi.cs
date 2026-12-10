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
        view.OptionsView.ShowGroupPanel = true;
        view.OptionsView.ShowAutoFilterRow = true;
        view.OptionsView.ColumnAutoWidth = true;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsFind.AlwaysVisible = false;
        view.OptionsFind.ShowCloseButton = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        if (cokluSecim)
        {
            view.OptionsSelection.MultiSelect = true;
            view.OptionsSelection.MultiSelectMode = GridMultiSelectMode.CheckBoxRowSelect;
        }
        return grid;
    }

    /// <summary>Grid'e sütun ekler. alan: satır modelindeki özellik adı.</summary>
    public static GridColumn Kolon(GridView view, string alan, string baslik, int genislik = 100)
    {
        var c = view.Columns.AddVisible(alan);
        c.Caption = baslik;
        c.Width = genislik;
        return c;
    }

    public static GridColumn ParaKolonu(GridView view, string alan, string baslik, int genislik = 110)
    {
        var c = Kolon(view, alan, baslik, genislik);
        c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        c.DisplayFormat.FormatString = "N0";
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

    /// <summary>Çoklu seçimdeki (onay kutulu) satırları tür güvenli döndürür.</summary>
    public static List<T> SeciliSatirlar<T>(GridView view) where T : class
    {
        var sonuc = new List<T>();
        foreach (var h in view.GetSelectedRows())
            if (h >= 0 && view.GetRow(h) is T satir) sonuc.Add(satir);
        return sonuc;
    }

    // ---------- Araç çubuğu ----------

    /// <summary>Üstte duran, düğmelerden oluşan basit araç çubuğu. eylem hataları çağıranın sarmalayıcısıyla yönetilir.</summary>
    public static PanelControl AracCubugu(params (string Metin, Func<Task> Eylem)[] dugmeler)
    {
        var akis = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent
        };
        foreach (var (metin, eylem) in dugmeler)
            akis.Controls.Add(Dugme(metin, eylem));
        var panel = new PanelControl
        {
            Dock = DockStyle.Top,
            Height = 46,
            BorderStyle = BorderStyles.NoBorder,
            Padding = new Padding(0, 4, 0, 4)
        };
        panel.Controls.Add(akis);
        return panel;
    }

    /// <summary>Araç çubuğuna ek kontrol (filtre kutusu gibi) eklemek için panelin içindeki akış paneli.</summary>
    public static FlowLayoutPanel AkisPaneli(PanelControl aracCubugu) => (FlowLayoutPanel)aracCubugu.Controls[0];

    public static SimpleButton Dugme(string metin, Func<Task> eylem, int genislik = 0)
    {
        var d = new SimpleButton { Text = metin, Height = 32, Margin = new Padding(0, 0, 8, 0) };
        d.Width = genislik > 0 ? genislik : Math.Max(96, TextRenderer.MeasureText(metin, SystemFonts.DefaultFont).Width + 32);
        // async void yalnızca olay işleyicide kabul edilir; hata yönetimi eylemin içindeki sarmalayıcıdadır.
        d.Click += async (_, _) => await eylem();
        return d;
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
        if (uyari) e.Appearance.ForeColor = Color.FromArgb(180, 83, 9);
        return e;
    }

    // ---------- Dosya ----------

    /// <summary>Dosyayı varsayılan uygulamayla açar (hatalar sessizce yutulmaz; çağıran yakalar).</summary>
    public static void DosyaAc(string yol) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(yol) { UseShellExecute = true });
}
