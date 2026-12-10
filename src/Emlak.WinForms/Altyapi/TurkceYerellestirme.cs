using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Localization;

namespace Emlak.WinForms.Altyapi;

/// <summary>
/// DevExpress'in sık görünen İngilizce metinlerinin Türkçe karşılıkları. Tam yerelleştirme için DevExpress
/// Localization Service'ten indirilen "tr" uydu derlemeleri çıktı klasörüne eklenebilir (README).
/// Bilinmeyen metinler varsayılan (İngilizce) kalır.
/// </summary>
public static class TurkceYerellestirme
{
    public static void Uygula()
    {
        GridLocalizer.Active = new TurkceGridMetinleri();
        Localizer.Active = new TurkceEditorMetinleri();
    }

    private sealed class TurkceGridMetinleri : GridLocalizer
    {
        public override string GetLocalizedString(GridStringId id) => id switch
        {
            GridStringId.GridGroupPanelText => "Gruplamak için sütun başlığını buraya sürükleyin",
            GridStringId.FindControlFindButton => "Ara",
            GridStringId.FindControlClearButton => "Temizle",
            GridStringId.FindNullPrompt => "Aranacak metni yazın…",
            _ => base.GetLocalizedString(id)
        };
    }

    private sealed class TurkceEditorMetinleri : Localizer
    {
        public override string GetLocalizedString(StringId id) => id switch
        {
            StringId.XtraMessageBoxOkButtonText => "Tamam",
            StringId.XtraMessageBoxCancelButtonText => "Vazgeç",
            StringId.XtraMessageBoxYesButtonText => "Evet",
            StringId.XtraMessageBoxNoButtonText => "Hayır",
            _ => base.GetLocalizedString(id)
        };
    }
}
