using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;

namespace Emlak.Desktop;

/// <summary>Gömülü Views/*.xaml dosyalarını çalışma anında yükler.</summary>
public static class XamlYukleyici
{
    public static T Yukle<T>(string ad) where T : class
    {
        using var akis = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Views/{ad}.xaml")
            ?? throw new InvalidOperationException($"Gömülü arayüz dosyası bulunamadı: {ad}.xaml");
        return (T)XamlReader.Load(akis);
    }

    public static ResourceDictionary TemaYukle() => Yukle<ResourceDictionary>("Tema");

    /// <summary>XAML yüklenemezse çökmek yerine hatayı ekranda gösterir.</summary>
    public static FrameworkElement GorunumYukle(string ad)
    {
        try { return Yukle<FrameworkElement>(ad); }
        catch (Exception e)
        {
            return new ScrollViewer
            {
                Content = new TextBlock
                {
                    Text = $"'{ad}' ekranı yüklenemedi:\n\n{e}", Foreground = System.Windows.Media.Brushes.Firebrick,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(24)
                }
            };
        }
    }
}
