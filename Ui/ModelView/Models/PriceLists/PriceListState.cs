namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Откуда программа знает колонки прайс-листа.</summary>
    public enum PriceListState
    {
        /// <summary>Их отметил пользователь.</summary>
        Marked,

        /// <summary>Узнаны по заголовкам.</summary>
        ByHeaders,

        /// <summary>Не узнаны: из файла ничего не прочитается.</summary>
        Unknown,

        /// <summary>Разметка есть, но строки сдвинулись: читать по ней нельзя.</summary>
        Moved,
    }
}
