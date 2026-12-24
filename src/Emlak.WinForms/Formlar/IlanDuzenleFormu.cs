using System.IO;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraLayout;
using Emlak.Data;
using Emlak.Data.Hatalar;
using Emlak.Shared;
using Emlak.WinForms.Altyapi;
using Emlak.WinForms.Core.Bicim;
using Emlak.WinForms.Core.Modeller;
using Emlak.WinForms.Core.Servisler;

namespace Emlak.WinForms.Formlar;

/// <summary>İlan ekleme/düzenleme penceresi (KayitDuzenleFormu&lt;IlanDuzenlemeModeli&gt; türevi). LayoutControl + DevExpress editörleri.</summary>
public sealed class IlanDuzenleFormu : KayitDuzenleFormu<IlanDuzenlemeModeli>
{
    private readonly TextEdit _baslik = new();
    private readonly MemoEdit _aciklama = new();
    private readonly SimpleButton _aiAciklama = new() { Text = "AI ile açıklama yaz" };
    private readonly ComboBoxEdit _tur = UiYardimcisi.SecenekKutusu(Etiketler.Turler());
    private readonly ComboBoxEdit _tip = UiYardimcisi.SecenekKutusu(Etiketler.Tipler());
    private readonly ComboBoxEdit _durum = UiYardimcisi.SecenekKutusu(Etiketler.Durumlar());
    private readonly SpinEdit _fiyat = new();
    private readonly TextEdit _il = new();
    private readonly TextEdit _ilce = new();
    private readonly TextEdit _mahalle = new();
    private readonly TextEdit _oda = new();
    private readonly TextEdit _m2 = new();
    private readonly TextEdit _binaYasi = new();
    private readonly TextEdit _kat = new();
    private readonly LookUpEdit _sahip = new();
    private readonly SimpleButton _fotograflar = new() { Text = "Fotoğraflar…" };
    private readonly ButtonEdit _konum = new();
    private readonly LabelControl _bekleyenBilgi = new() { AutoSizeMode = LabelAutoSizeMode.None, Width = 300, Height = 20 };
    private readonly SimpleButton _bekleyenTemizle = new() { Text = "Seçimi temizle", Visible = false };
    /// <summary>Yeni ilanda kaydetmeden önce seçilen fotoğraflar; ilan kaydedilince yüklenir.</summary>
    private readonly List<string> _bekleyenFotograflar = new();
    private double? _enlem, _boylam;
    private IlanDurumu _ilkDurum;

    /// <summary>Fotoğraf penceresinde ekleme/silme yapıldıysa true (liste yenilensin diye).</summary>
    public bool FotograflarDegisti { get; private set; }

    /// <summary>Yeni ilan kaydedildiyse kimliği; düzenlemede null.</summary>
    public int? YeniIlanId { get; private set; }

    public IlanDuzenleFormu(UygulamaBaglami baglam, IlanDuzenlemeModeli model)
        : base(baglam, model, model.YeniKayit ? "Yeni ilan" : "İlanı düzenle")
    {
        this.BoyutAyarla(680, 560);
    }

    protected override void AlanlariOlustur()
    {
        foreach (var d in new[] { _aiAciklama, _fotograflar, _bekleyenTemizle })
        {
            UiYardimcisi.DugmeStili(d, birincil: false);
            d.Size = LogicalToDeviceUnits(new Size(170, 32));
        }
        _bekleyenBilgi.Height = LogicalToDeviceUnits(20);

        _fiyat.Properties.MinValue = 0;
        _fiyat.Properties.MaxValue = 1_000_000_000_000m;
        _fiyat.Properties.Increment = 1000;
        _fiyat.Properties.IsFloatValue = false;
        _fiyat.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _fiyat.Properties.DisplayFormat.FormatString = "N0";
        _fiyat.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _fiyat.Properties.EditFormat.FormatString = "N0";

        _oda.ToolTip = "Örn. 3+1";
        _aciklama.Properties.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;

        _sahip.Properties.DisplayMember = nameof(Secenek<int>.Etiket);
        _sahip.Properties.ValueMember = nameof(Secenek<int>.Deger);
        _sahip.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek<int>.Etiket), "Ev sahibi"));
        _sahip.Properties.ShowHeader = false;
        _sahip.Properties.NullText = "(Yok)";

        // Zorunlu/temel alanlar üstte; geri kalanı "Diğer bilgiler" altında açılıp kapanır (varsayılan kapalı).
        Ekle("Başlık *", _baslik);
        Ekle("Tür", _tur);
        Ekle("Tip", _tip);
        Ekle("Fiyat (₺) *", _fiyat);
        Ekle("İl *", _il);
        Ekle("İlçe *", _ilce);
        Ekle("Oda sayısı", _oda);
        Ekle("Metrekare", _m2);

        var diger = Yerlesim.AddGroup("Diğer bilgiler");
        diger.ExpandButtonVisible = true;
        var aciklamaOgesi = diger.AddItem("Açıklama", _aciklama);
        aciklamaOgesi.SizeConstraintsType = SizeConstraintsType.Custom;
        aciklamaOgesi.MinSize = LogicalToDeviceUnits(new Size(100, 110));
        aciklamaOgesi.MaxSize = LogicalToDeviceUnits(new Size(0, 160));
        diger.AddItem("", _aiAciklama).TextVisible = false;
        diger.AddItem("Mahalle", _mahalle);
        diger.AddItem("Haritada konum", _konum);
        diger.AddItem("Bina yaşı", _binaYasi);
        diger.AddItem("Kat", _kat);
        diger.AddItem("Durum", _durum);
        diger.AddItem("Ev sahibi", _sahip);
        diger.AddItem("Fotoğraflar", _fotograflar);
        if (Model.Id is null)
        {
            // Yeni ilan: dosyalar kuyruğa alınır, Kaydet'ten sonra yüklenir.
            _fotograflar.Text = "Fotoğraf ekle…";
            _fotograflar.ToolTip = "Seçilen fotoğraflar ilan kaydedilince yüklenir.";
            diger.AddItem("", _bekleyenTemizle).TextVisible = false;
            diger.AddItem("", _bekleyenBilgi).TextVisible = false;
            _bekleyenTemizle.Click += (_, _) => { _bekleyenFotograflar.Clear(); BekleyenleriGoster(); };
        }
        diger.Expanded = false;

        // DXValidationProvider kuralları (Kaydet'te çalışır; hatalı editörde simge çıkar)
        Dogrulama.SetValidationRule(_baslik, Kurallar.Gerekli("Başlık gerekli."));
        Dogrulama.SetValidationRule(_fiyat, Kurallar.Pozitif("Fiyat 0'dan büyük olmalı."));
        Dogrulama.SetValidationRule(_il, Kurallar.Gerekli("İl gerekli."));
        Dogrulama.SetValidationRule(_ilce, Kurallar.Gerekli("İlçe gerekli."));
        Dogrulama.SetValidationRule(_oda, Kurallar.Desen("Oda sayısı '3+1' biçiminde olmalı.", @"^\d{1,2}\s*(\+\s*\d{1,2})?$"));

        // Konum kutusuna yazılmaz; düğmeyle (ya da kutuya tıklayarak) harita penceresi açılır.
        _konum.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _konum.Properties.Buttons.Clear();
        _konum.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Glyph) { Caption = "Haritadan seç…" });
        _konum.ButtonClick += (_, _) => KonumSec();
        _konum.Click += (_, _) => KonumSec();

        _aiAciklama.Click += async (_, _) => await AiAciklamaYazAsync();
        _fotograflar.Click += (_, _) => FotograflariAc();
    }

    private void KonumSec()
    {
        using var f = new KonumSecFormu(_enlem, _boylam, _il.Text, _ilce.Text, _mahalle.Text);
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _enlem = f.Enlem;
        _boylam = f.Boylam;
        KonumuGoster();
        // Haritadan seçilen noktanın adresi il/ilçe/mahalle kutularına yazılır; kullanıcı düzeltebilir.
        if (f.Adres is { } adres)
        {
            if (!string.IsNullOrWhiteSpace(adres.Il)) _il.Text = adres.Il;
            if (!string.IsNullOrWhiteSpace(adres.Ilce)) _ilce.Text = adres.Ilce;
            if (!string.IsNullOrWhiteSpace(adres.Mahalle)) _mahalle.Text = adres.Mahalle;
        }
    }

    private void KonumuGoster() =>
        _konum.Text = _enlem is { } en && _boylam is { } bo ? HaritaYardimcisi.Metin(en, bo) : "Seçilmedi";

    private void BekleyenleriGoster()
    {
        _bekleyenBilgi.Text = _bekleyenFotograflar.Count == 0 ? "" : $"{_bekleyenFotograflar.Count} fotoğraf seçildi (kaydedilince yüklenecek)";
        _bekleyenTemizle.Visible = _bekleyenFotograflar.Count > 0;
    }

    private void BekleyenFotografSec()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "İlan fotoğrafı seç",
            Filter = "Görseller (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            Multiselect = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var hatalar = new List<string>();
        foreach (var dosya in dlg.FileNames)
        {
            if (_bekleyenFotograflar.Contains(dosya, StringComparer.OrdinalIgnoreCase)) continue;
            try
            {
                var info = new FileInfo(dosya);
                if (!info.Exists) throw new FormHatasi("Dosya bulunamadı.");
                FotografKurallari.Dogrula(info.Length, _bekleyenFotograflar.Count);
                _bekleyenFotograflar.Add(dosya);
            }
            catch (Exception e) when (e is FormHatasi or IOException)
            {
                hatalar.Add($"{Path.GetFileName(dosya)}: {e.Message}");
            }
        }
        BekleyenleriGoster();
        if (hatalar.Count > 0) Baglam.Mesajlar.Uyari(string.Join(Environment.NewLine, hatalar), "Bazı fotoğraflar eklenemedi");
    }

    private void FotograflariAc()
    {
        if (Model.Id is null) { BekleyenFotografSec(); return; }
        var id = Model.Id.Value;
        using var f = new IlanFotograflariFormu(Baglam, id, string.IsNullOrWhiteSpace(_baslik.Text) ? Model.Baslik : _baslik.Text);
        f.ShowDialog(this);
        if (f.Degisti) FotograflarDegisti = true;
    }

    protected override async Task HazirlikAsync()
    {
        var sahipler = await Baglam.Servisler.CalistirAsync((k, ct) => k.EvSahipleri.ListeleAsync(ct));
        var liste = new List<Secenek<int>> { new("(Yok)", 0) };
        liste.AddRange(sahipler.Select(s => new Secenek<int>(s.AdSoyad, s.Id)));
        _sahip.Properties.DataSource = liste;
    }

    protected override void ModeldenDoldur()
    {
        _ilkDurum = Model.Durum;
        _baslik.Text = Model.Baslik;
        _aciklama.Text = Model.Aciklama ?? "";
        UiYardimcisi.SecimAyarla(_tur, Model.Tur);
        UiYardimcisi.SecimAyarla(_tip, Model.Tip);
        UiYardimcisi.SecimAyarla(_durum, Model.Durum);
        _fiyat.Value = Model.Fiyat;
        _il.Text = Model.Il;
        _ilce.Text = Model.Ilce;
        _mahalle.Text = Model.Mahalle ?? "";
        _oda.Text = Model.OdaSayisi ?? "";
        _m2.Text = Model.M2?.ToString() ?? "";
        _binaYasi.Text = Model.BinaYasi?.ToString() ?? "";
        _kat.Text = Model.Kat?.ToString() ?? "";
        _sahip.EditValue = Model.EvSahibiId ?? 0;
        _enlem = Model.Enlem;
        _boylam = Model.Boylam;
        KonumuGoster();
    }

    /// <summary>Harita konumu ve bekleyen fotoğraflar editörlerde tutulmaz; kapanırken bunların değişikliği de sorulur.</summary>
    protected override string EkDurum() => $"{_enlem}|{_boylam}|{string.Join("|", _bekleyenFotograflar)}";

    protected override void ModeleAktar()
    {
        Model.Baslik = _baslik.Text;
        Model.Aciklama = _aciklama.Text;
        Model.Tur = UiYardimcisi.SecimOku<IlanTuru>(_tur);
        Model.Tip = UiYardimcisi.SecimOku<IlanTipi>(_tip);
        Model.Durum = UiYardimcisi.SecimOku<IlanDurumu>(_durum);
        Model.Fiyat = _fiyat.Value;
        Model.Il = _il.Text;
        Model.Ilce = _ilce.Text;
        Model.Mahalle = _mahalle.Text;
        Model.OdaSayisi = GirdiAyristirici.OdaSayisi(_oda.Text);
        Model.M2 = TamsayiOku(_m2, "Metrekare");
        Model.BinaYasi = TamsayiOku(_binaYasi, "Bina yaşı");
        Model.Kat = TamsayiOku(_kat, "Kat");
        var sahipId = _sahip.EditValue is int id ? id : 0;
        Model.EvSahibiId = sahipId > 0 ? sahipId : null;
        Model.Enlem = _enlem;
        Model.Boylam = _boylam;
    }

    protected override async Task KaydetAsync(IlanDuzenlemeModeli model, ServisKapsami kapsam, CancellationToken ct)
    {
        var dto = model.DtoOlustur();
        if (model.Id is { } id)
            await kapsam.Ilanlar.GuncelleAsync(id, dto, ct);
        else
            YeniIlanId = (await kapsam.Ilanlar.OlusturAsync(dto, ct)).Id;
    }

    /// <summary>İlan satıldı/kiralandı yapılıyorsa ve açık randevusu varsa iptal edileceklerini sorar.</summary>
    protected override Task<bool> KayitOnayiAsync() =>
        Model.Id is { } id && Model.Durum != _ilkDurum ? IlanKapatma.OnaylaAsync(Baglam, id, Model.Durum) : Task.FromResult(true);

    /// <summary>Yeni ilan eklendiyse, aranan kriterleri uyan müşterileri gösterir.</summary>
    protected override async Task KaydedildiktenSonraAsync()
    {
        if (YeniIlanId is not { } ilanId) return;
        await BekleyenFotograflariYukleAsync(ilanId);
        var uyanlar = await Baglam.Servisler.CalistirAsync((k, ct) => k.Portfoy.EslesenMusterilerAsync(ilanId, null, ct));
        if (uyanlar.Count == 0) return;
        using var f = new YeniIlanEslesmeFormu(Model.Baslik, uyanlar);
        f.ShowDialog(this);
    }

    /// <summary>Kaydedilen yeni ilana, formda seçilen fotoğrafları yükler. Hata olursa ilan kayıtlı kalır, kullanıcı uyarılır.</summary>
    private async Task BekleyenFotograflariYukleAsync(int ilanId)
    {
        if (_bekleyenFotograflar.Count == 0) return;
        var hatalar = new List<string>();
        foreach (var dosya in _bekleyenFotograflar.ToList())
        {
            try
            {
                await Baglam.Servisler.CalistirAsync((k, ct) => Baglam.Fotograflar.EkleAsync(k.Db, ilanId, dosya, ct));
                FotograflarDegisti = true;
            }
            catch (Exception e)
            {
                hatalar.Add($"{Path.GetFileName(dosya)}: {HataCevirici.Cevir(e)}");
            }
        }
        if (hatalar.Count > 0)
            Baglam.Mesajlar.Uyari("İlan kaydedildi ancak bazı fotoğraflar yüklenemedi (ilanı düzenleyerek tekrar ekleyebilirsiniz):" + Environment.NewLine + string.Join(Environment.NewLine, hatalar), "Fotoğraflar");
    }

    private async Task AiAciklamaYazAsync()
    {
        try
        {
            ModeleAktar();
        }
        catch (FormHatasi e)
        {
            Baglam.Mesajlar.Uyari(e.Message, "Geçersiz bilgi");
            return;
        }
        if (string.IsNullOrWhiteSpace(Model.Baslik))
        {
            Baglam.Mesajlar.Uyari("Önce ilan başlığını ve temel bilgileri girin.", "Eksik bilgi");
            return;
        }

        _aiAciklama.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var metin = await Baglam.Ai.IlanAciklamasiUretAsync(Model.GeciciIlan());
            if (string.IsNullOrWhiteSpace(metin)) { Baglam.Mesajlar.Bilgi("Yapay zeka boş bir yanıt döndürdü."); return; }
            // Önce öneri gösterilir; kullanıcı düzenleyip kabul eder ya da vazgeçer (mevcut açıklama körlemesine ezilmez).
            using var onizleme = new AiOnizlemeFormu(_aciklama.Text, metin.Trim());
            if (onizleme.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(onizleme.Metin)) return;
            _aciklama.Text = onizleme.Metin;
        }
        catch (EmlakHatasi e) // YapayZekaHatasi dahil: anahtar yok, ağ hatası vb. Türkçe mesaj gösterilir
        {
            Baglam.Mesajlar.Uyari(e.Message, "Yapay zeka");
        }
        catch (Exception e)
        {
            Baglam.Mesajlar.Hata(HataCevirici.Cevir(e));
        }
        finally
        {
            UseWaitCursor = false;
            if (!IsDisposed) _aiAciklama.Enabled = true;
        }
    }
}
