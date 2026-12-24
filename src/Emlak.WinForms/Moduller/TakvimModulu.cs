using DevExpress.XtraEditors;
using DevExpress.XtraScheduler;
using DevExpress.XtraScheduler.Drawing;
using Emlak.Shared;
using Emlak.Data.Services;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Formlar;
using Padding = System.Windows.Forms.Padding;

namespace Emlak.WinForms.Moduller;

/// <summary>
/// Randevu takvimi (gün / hafta / ay). Takvim yalnızca gösterir: DevExpress'in kendi ekleme, düzenleme, silme ve sürükleme
/// işlemleri kapalıdır; tüm değişiklikler IRandevuServisi'nden geçer ki çakışma ve yetki denetimi atlanamasın.
/// </summary>
public sealed class TakvimModulu : ModulKontrolu
{
    private static readonly SchedulerViewType[] Gorunumler = { SchedulerViewType.Day, SchedulerViewType.FullWeek, SchedulerViewType.Month };
    private static readonly Color GecmisRengi = Color.FromArgb(226, 232, 240);
    private static readonly Color BekleyenRengi = Color.FromArgb(253, 230, 170);
    private static readonly Color OnayliRengi = Color.FromArgb(187, 230, 200);

    private readonly SchedulerDataStorage _depo = new();
    private readonly SchedulerControl _takvim = new() { Dock = DockStyle.Fill };
    private readonly SegmentSecici _gorunum = new("Gün", "Hafta", "Ay") { Margin = Tasarim.Olcek(new Padding(0, 0, 16, 0)) };
    private readonly Label _aralik = new() { AutoSize = true, ForeColor = Tasarim.Yazi, Font = Tasarim.Yari(11.5f), Margin = Tasarim.Olcek(new Padding(8, 8, 16, 0)) };

    public TakvimModulu(UygulamaBaglami baglam) : base(baglam, "Takvim")
    {
        _depo.EnableReminders = false;
        _takvim.DataStorage = _depo;
        TakvimiAyarla();

        var arac = UiYardimcisi.AracCubugu(
            ("Yeni randevu", () => EkleAsync(_takvim.SelectedInterval.Start)),
            ("‹", () => { _takvim.Services.DateTimeNavigation.NavigateBackward(); return Task.CompletedTask; }),
            ("Bugün", () => { _takvim.Start = DateTime.Today; return Task.CompletedTask; }),
            ("›", () => { _takvim.Services.DateTimeNavigation.NavigateForward(); return Task.CompletedTask; }),
            ("Yenile", YenileAsync));
        var akis = UiYardimcisi.AkisPaneli(arac);
        foreach (var ok in akis.Controls.OfType<SimpleButton>().Where(d => d.Text is "‹" or "›")) ok.Width = Tasarim.Olcek(44);
        akis.Controls.Add(_gorunum);
        akis.Controls.Add(_aralik);
        _gorunum.SeciliDegisti += (_, _) => _takvim.ActiveViewType = Gorunumler[_gorunum.SeciliIndeks];
        _gorunum.SeciliIndeks = 1;

        var renkler = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Tasarim.Olcek(28), BackColor = Color.Transparent, Padding = Tasarim.Olcek(new Padding(0, 6, 0, 0)) };
        foreach (var (metin, renk) in new[] { ("Bekliyor", BekleyenRengi), ("Onaylandı", OnayliRengi), ("Geçmiş", GecmisRengi) })
        {
            renkler.Controls.Add(new Panel { Size = Tasarim.Olcek(new Size(14, 14)), BackColor = renk, Margin = Tasarim.Olcek(new Padding(0, 2, 6, 0)) });
            renkler.Controls.Add(new Label { Text = metin, AutoSize = true, ForeColor = Tasarim.YaziSoluk, Font = Tasarim.Font(9f), Margin = Tasarim.Olcek(new Padding(0, 0, 18, 0)) });
        }

        var kart = new KartPaneli(ic: 6) { Dock = DockStyle.Fill };
        kart.Controls.Add(_takvim);
        IcerikAlani.Controls.Add(kart);
        IcerikAlani.Controls.Add(renkler);
        IcerikAlani.Controls.Add(arac);
        kart.BringToFront();
        AralikYaz();
    }

    private void TakvimiAyarla()
    {
        var o = _takvim.OptionsCustomization;
        o.AllowAppointmentCreate = o.AllowAppointmentEdit = o.AllowAppointmentDelete = o.AllowAppointmentDrag = UsedAppointmentType.None;
        o.AllowAppointmentDragBetweenResources = o.AllowAppointmentResize = o.AllowAppointmentCopy = o.AllowInplaceEditor = UsedAppointmentType.None;
        o.AllowDisplayAppointmentForm = AllowDisplayAppointmentForm.Never;
        o.AllowDisplayAppointmentFlyout = false;
        _takvim.EditAppointmentFormShowing += (_, e) => e.Handled = true;
        // Hazır sağ tık menüsü İngilizce ekleme/düzenleme komutları içerir.
        _takvim.PopupMenuShowing += (_, e) => e.Menu?.Items.Clear();

        _takvim.OptionsView.FirstDayOfWeek = FirstDayOfWeek.Monday;
        _takvim.OptionsView.NavigationButtons.Visibility = NavigationButtonVisibility.Never;
        _takvim.Views.WorkWeekView.Enabled = false;
        _takvim.Views.WeekView.Enabled = false;
        _takvim.Views.TimelineView.Enabled = false;
        _takvim.Views.GanttView.Enabled = false;
        _takvim.Views.AgendaView.Enabled = false;
        _takvim.Views.FullWeekView.Enabled = true;
        foreach (var v in new DayView[] { _takvim.DayView, _takvim.FullWeekView })
        {
            v.TimeScale = TimeSpan.FromMinutes(30);
            v.ShowAllDayArea = false;
            v.TopRowTime = TimeSpan.FromHours(9);
        }
        _takvim.MonthView.CompressWeekend = false;
        _takvim.Start = DateTime.Today;

        _takvim.AppointmentViewInfoCustomizing += (_, e) =>
        {
            if (e.ViewInfo.Appointment.Id is not RandevuSatiri s) return;
            e.ViewInfo.Appearance.BackColor = s.Bitis < DateTime.Now ? GecmisRengi : s.Bekliyor ? BekleyenRengi : OnayliRengi;
            e.ViewInfo.Appearance.ForeColor = Tasarim.Yazi;
        };
        _takvim.VisibleIntervalChanged += (_, _) => AralikYaz();
        _takvim.ActiveViewChanged += (_, _) =>
        {
            var i = Array.IndexOf(Gorunumler, _takvim.ActiveViewType);
            if (i >= 0) _gorunum.SeciliIndeks = i;
            AralikYaz();
        };
        _takvim.MouseDoubleClick += async (_, e) => { if (e.Button == MouseButtons.Left) await CiftTiklamaAsync(e.Location); };
    }

    private void AralikYaz()
    {
        var araliklar = _takvim.ActiveView.GetVisibleIntervals();
        if (araliklar.Count == 0) return;
        var bas = araliklar.Start;
        var son = araliklar.End.AddTicks(-1);
        var tr = Bicimlendirici.Tr;
        _aralik.Text = _takvim.ActiveViewType switch
        {
            // Ay görünümü önceki ayın son günleriyle başlayabilir; ortadaki gün gösterilen aydadır.
            SchedulerViewType.Month => bas.AddTicks((son - bas).Ticks / 2).ToString("MMMM yyyy", tr),
            SchedulerViewType.Day => bas.ToString("d MMMM yyyy dddd", tr),
            _ => $"{bas.ToString(bas.Month == son.Month ? "%d" : "d MMMM", tr)} – {son.ToString("d MMMM yyyy", tr)}"
        };
    }

    protected override async Task VeriYukleAsync()
    {
        var (randevular, saatler) = await Baglam.Servisler.CalistirAsync(async (k, ct) =>
            (await k.Randevular.ListeleAsync(null, null, ct), await k.Randevular.MusaitSaatleriGetirAsync(ct)));

        _takvim.BeginUpdate();
        try
        {
            CalismaSaatleriniUygula(saatler);
            _depo.Appointments.Clear();
            // Reddedilen ve iptal edilenler takvimde yer tutmaz; Randevular sayfasının geçmiş sekmesindedir.
            foreach (var s in randevular.Select(r => new RandevuSatiri(r.ToDto())).Where(s => s.IptalEdilebilir))
            {
                var a = _depo.CreateAppointment(AppointmentType.Normal, s.Baslangic, s.Bitis, $"{s.TalepEden} · {s.IlanBaslik}");
                a.SetId(s);
                _depo.Appointments.Add(a);
            }
        }
        finally { _takvim.EndUpdate(); }
        AralikYaz();
    }

    /// <summary>Ayarlar'daki haftalık çalışma saatleri takvimde açık renkle görünür; dışı gölgelidir.</summary>
    private void CalismaSaatleriniUygula(List<Emlak.Data.Models.MusaitSaat> saatler)
    {
        if (saatler.Count == 0) return;
        var bas = saatler.Min(s => s.Baslangic).ToTimeSpan();
        var bit = saatler.Max(s => s.Bitis).ToTimeSpan();
        foreach (var v in new DayView[] { _takvim.DayView, _takvim.FullWeekView })
        {
            v.WorkTime = new TimeOfDayInterval(bas, bit);
            v.TopRowTime = bas;
        }
        var gunler = (WeekDays)0;
        foreach (var g in saatler.Select(s => s.GunHaftasi).Distinct()) gunler |= (WeekDays)(1 << g);
        _takvim.WorkDays.Clear();
        _takvim.WorkDays.Add(gunler);
    }

    private async Task CiftTiklamaAsync(Point nokta)
    {
        var vurus = _takvim.ActiveView.CalcHitInfo(nokta, false);
        var randevu = vurus.FindHitInfo(SchedulerHitTest.AppointmentContent | SchedulerHitTest.AppointmentMoveEdge
            | SchedulerHitTest.AppointmentResizingTopEdge | SchedulerHitTest.AppointmentResizingBottomEdge
            | SchedulerHitTest.AppointmentResizingLeftEdge | SchedulerHitTest.AppointmentResizingRightEdge);
        if (randevu.ViewInfo is AppointmentViewInfo { Appointment.Id: RandevuSatiri satir })
        {
            using var f = new RandevuDetayFormu(Baglam, satir);
            f.ShowDialog(FindForm());
            if (f.Degisti) await YenileAsync();
            return;
        }
        if (vurus.FindHitInfo(SchedulerHitTest.Cell).ViewInfo is SelectableIntervalViewInfo { Interval: { } aralik })
            await EkleAsync(aralik.Start);
    }

    private async Task EkleAsync(DateTime baslangic)
    {
        var model = new RandevuEklemeModeli { Tarih = DateOnly.FromDateTime(baslangic) };
        // Ay görünümünde hücre bütün gündür: saat bilinmez, formun varsayılan saati kalır.
        if (baslangic.TimeOfDay != TimeSpan.Zero) model.Saat = TimeOnly.FromDateTime(baslangic);
        using var f = new RandevuEkleFormu(Baglam, model);
        if (f.ShowDialog(FindForm()) == DialogResult.OK) await YenileAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _depo.Dispose();
        base.Dispose(disposing);
    }
}
