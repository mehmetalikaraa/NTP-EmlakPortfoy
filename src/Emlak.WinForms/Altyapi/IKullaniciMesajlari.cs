using DevExpress.XtraEditors;

namespace Emlak.WinForms.Altyapi;

/// <summary>Kullanıcıya mesaj gösterme sözleşmesi. Modüller XtraMessageBox'ı doğrudan çağırmaz; bu arayüzü kullanır (test/değiştirme kolaylığı).</summary>
public interface IKullaniciMesajlari
{
    void Bilgi(string mesaj, string baslik = "Bilgi");
    void Uyari(string mesaj, string baslik = "Uyarı");
    void Hata(string mesaj, string baslik = "Hata");
    /// <summary>Evet/Hayır sorusu; Evet ise true.</summary>
    bool Onay(string soru, string baslik = "Onay");
}

/// <summary>IKullaniciMesajlari'nın DevExpress XtraMessageBox uygulaması.</summary>
public sealed class XtraKullaniciMesajlari : IKullaniciMesajlari
{
    public void Bilgi(string mesaj, string baslik = "Bilgi") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Information);

    public void Uyari(string mesaj, string baslik = "Uyarı") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Warning);

    public void Hata(string mesaj, string baslik = "Hata") =>
        XtraMessageBox.Show(mesaj, baslik, MessageBoxButtons.OK, MessageBoxIcon.Error);

    public bool Onay(string soru, string baslik = "Onay") =>
        XtraMessageBox.Show(soru, baslik, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
