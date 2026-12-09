using System.Diagnostics;
using System.Windows;
using Emlak.Desktop.Core.Services;
using Emlak.Desktop.Core.ViewModels;
using Microsoft.Win32;

namespace Emlak.Desktop;

public class WpfEtkilesim : IKullaniciEtkilesimi
{
    private static Window? Sahip => Application.Current?.MainWindow;

    public void Bilgi(string mesaj) => Goster(mesaj, MessageBoxImage.Information);
    public void Hata(string mesaj) => Goster(mesaj, MessageBoxImage.Warning);

    private static void Goster(string mesaj, MessageBoxImage simge)
    {
        if (Sahip is { } s) MessageBox.Show(s, mesaj, "Emlak", MessageBoxButton.OK, simge);
        else MessageBox.Show(mesaj, "Emlak", MessageBoxButton.OK, simge);
    }

    public bool Onayla(string soru) =>
        MessageBox.Show(Sahip!, soru, "Onay", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public string? PdfKaydetYoluSec(string onerilenAd)
    {
        var d = new SaveFileDialog
        {
            Title = "Portföy PDF'ini kaydet", Filter = "PDF dosyası (*.pdf)|*.pdf", DefaultExt = ".pdf",
            FileName = onerilenAd, AddExtension = true, OverwritePrompt = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        return d.ShowDialog(Sahip) == true ? d.FileName : null;
    }

    public IReadOnlyList<string> FotografSec()
    {
        var d = new OpenFileDialog
        {
            Title = "Fotoğraf seç", Multiselect = true,
            Filter = "Fotoğraflar (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp"
        };
        return d.ShowDialog(Sahip) == true ? d.FileNames : Array.Empty<string>();
    }

    public void PanoyaKopyala(string metin)
    {
        try { Clipboard.SetText(metin); }
        catch (System.Runtime.InteropServices.COMException) { Hata("Pano şu an kullanılamıyor, tekrar deneyin."); }
    }

    public void DosyaAc(string yol)
    {
        try { Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true }); }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException)
        { Hata($"Dosya açılamadı ({e.Message}). Dosya şuraya kaydedildi: {yol}"); }
    }

    public void YeniIlanEslesmeleriniGoster(YeniIlanEslesmeViewModel vm)
    {
        var kutu = new GorunumKutusu { Model = vm };
        var p = new Window
        {
            Title = "Uyan müşteriler", Width = 640, Height = 460, MinWidth = 520, MinHeight = 320,
            Owner = Sahip, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Content = kutu
        };
        p.ShowDialog();
    }
}
