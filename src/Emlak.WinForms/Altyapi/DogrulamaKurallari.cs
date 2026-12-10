using DevExpress.XtraEditors.DXErrorProvider;
using Emlak.WinForms.Core.Bicim;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// DevExpress ValidationRule'dan türeyen, koşulu bir temsilciyle veren genel kural (kalıtım).
/// DXValidationProvider.SetValidationRule(editor, kural) ile editöre bağlanır; hatalı alanda kırmızı uyarı simgesi gösterilir.
/// </summary>
public sealed class KosulKurali : ValidationRule
{
    private readonly Func<object?, bool> _gecerliMi;

    public KosulKurali(string hataMetni, Func<object?, bool> gecerliMi)
    {
        _gecerliMi = gecerliMi ?? throw new ArgumentNullException(nameof(gecerliMi));
        ErrorText = hataMetni;
        ErrorType = ErrorType.Critical;
    }

    public override bool Validate(Control control, object value) => _gecerliMi(value);
}

/// <summary>Sık kullanılan kuralların fabrikası.</summary>
public static class Kurallar
{
    public static KosulKurali Gerekli(string hataMetni) =>
        new(hataMetni, v => v is not null && v is not DBNull && !string.IsNullOrWhiteSpace(v.ToString()));

    public static KosulKurali Pozitif(string hataMetni) =>
        new(hataMetni, v => v is not null && v is not DBNull && decimal.TryParse(Convert.ToString(v, Bicimlendirici.Tr), System.Globalization.NumberStyles.Any, Bicimlendirici.Tr, out var d) && d > 0);

    public static KosulKurali Desen(string hataMetni, string regex, bool bosGecerli = true) =>
        new(hataMetni, v =>
        {
            var s = v?.ToString();
            if (string.IsNullOrWhiteSpace(s)) return bosGecerli;
            return System.Text.RegularExpressions.Regex.IsMatch(s.Trim(), regex);
        });
}
