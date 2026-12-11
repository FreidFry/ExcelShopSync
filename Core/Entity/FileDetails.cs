namespace Core.Entity
{
    /// <summary>
    /// Что программа увидела в файле: магазин, листы, колонки. Снимок — сама книга уже закрыта
    /// и файл не удерживается.
    /// </summary>
    /// <param name="ShopName">Магазин, определённый по заголовкам; <c>null</c> — не подошёл ни один шаблон или подошли несколько.</param>
    /// <param name="ShopCandidates">Подошедшие магазины, если их несколько: выбор — при запуске.</param>
    /// <param name="PriceList">Разметка прайс-листа, если она для этого файла есть.</param>
    public record FileDetails(
        string Path,
        string FileName,
        string? ShopName,
        IReadOnlyList<string> ShopCandidates,
        IReadOnlyList<SheetDetails> Sheets,
        PriceListMatch? PriceList
    );
}
