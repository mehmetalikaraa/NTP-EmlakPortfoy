using System.Windows;
using System.Windows.Controls;

namespace Emlak.Desktop;

/// <summary>PasswordBox.Password için bağlanabilir eklenti özelliği.</summary>
public static class SifreYardimcisi
{
    public static readonly DependencyProperty SifreProperty = DependencyProperty.RegisterAttached(
        "Sifre", typeof(string), typeof(SifreYardimcisi),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, SifreDegisti));

    public static string? GetSifre(DependencyObject o) => (string?)o.GetValue(SifreProperty);
    public static void SetSifre(DependencyObject o, string? v) => o.SetValue(SifreProperty, v);

    private static void SifreDegisti(DependencyObject o, DependencyPropertyChangedEventArgs e)
    {
        if (o is not PasswordBox pb) return;
        pb.PasswordChanged -= PbDegisti;
        var yeni = (string?)e.NewValue ?? "";
        if (pb.Password != yeni) pb.Password = yeni;
        pb.PasswordChanged += PbDegisti;
    }

    private static void PbDegisti(object sender, RoutedEventArgs e)
    {
        var pb = (PasswordBox)sender;
        SetSifre(pb, pb.Password);
    }
}
