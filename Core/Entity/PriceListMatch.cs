namespace Core.Entity
{
    /// <param name="Layout">Подходящая файлу разметка; номера строк уже поправлены под него.</param>
    /// <param name="NeedsCheck">Разметка от этого прайс-листа, но строки сдвинулись: читать по ней нельзя.</param>
    public record PriceListMatch(PriceListLayout Layout, bool NeedsCheck);
}
