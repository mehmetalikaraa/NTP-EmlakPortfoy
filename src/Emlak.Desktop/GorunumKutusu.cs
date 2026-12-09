using System.Windows;
using System.Windows.Controls;
using Emlak.Desktop.Core.ViewModels;

namespace Emlak.Desktop;

/// <summary>Model (ViewModel) nesnesine karşılık gelen XAML görünümünü yükleyip gösterir.</summary>
public class GorunumKutusu : ContentControl
{
    public static readonly DependencyProperty ModelProperty =
        DependencyProperty.Register(nameof(Model), typeof(object), typeof(GorunumKutusu), new PropertyMetadata(null, ModelDegisti));

    public object? Model { get => GetValue(ModelProperty); set => SetValue(ModelProperty, value); }

    private static readonly Dictionary<Type, string> Gorunumler = new()
    {
        [typeof(LoginViewModel)] = "Giris",
        [typeof(KabukViewModel)] = "Kabuk",
        [typeof(PanelViewModel)] = "Panel",
        [typeof(IlanlarViewModel)] = "Ilanlar",
        [typeof(MusterilerViewModel)] = "Musteriler",
        [typeof(EvSahipleriViewModel)] = "EvSahipleri",
        [typeof(RandevularViewModel)] = "Randevular",
        [typeof(AyarlarViewModel)] = "Ayarlar",
        [typeof(YeniIlanEslesmeViewModel)] = "YeniIlanEslesme",
    };

    private static void ModelDegisti(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var kutu = (GorunumKutusu)d;
        if (e.NewValue is null) { kutu.Content = null; return; }
        if (!Gorunumler.TryGetValue(e.NewValue.GetType(), out var ad)) { kutu.Content = null; return; }
        var gorunum = XamlYukleyici.GorunumYukle(ad);
        gorunum.DataContext = e.NewValue;
        kutu.Content = gorunum;
    }
}
