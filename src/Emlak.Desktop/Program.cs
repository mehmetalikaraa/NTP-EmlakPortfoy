using System.Net.Http;
using System.Windows;
using System.Windows.Data;
using Emlak.Desktop.Core.Services;
using Emlak.Desktop.Core.ViewModels;

namespace Emlak.Desktop;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show("Beklenmeyen bir hata oluştu:\n\n" + e.Exception.Message, "Emlak", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        app.Resources.MergedDictionaries.Add(XamlYukleyici.TemaYukle());

        var ayarDeposu = new AyarDeposu();
        var ayarlar = ayarDeposu.Yukle();
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var api = new ApiIstemci(http, ayarlar.ApiAdresi);
        var baglam = new Baglam(api, new WpfEtkilesim(), new DosyaServisi(), ayarDeposu);

        var pencere = new Window
        {
            Title = "Emlak Portföy ve Randevu Yönetimi",
            Width = 1280, Height = 800, MinWidth = 1100, MinHeight = 680,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = (System.Windows.Media.Brush)app.Resources["ArkaPlan"],
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            Icon = UygulamaIkonu.Olustur(),
            DataContext = new UygulamaViewModel(baglam)
        };
        var kutu = new GorunumKutusu();
        kutu.SetBinding(GorunumKutusu.ModelProperty, new Binding("Aktif"));
        pencere.Content = kutu;
        app.Run(pencere);
    }
}
