namespace Core.Entity
{
    /// <summary>
    /// Что программа увидела в файле: магазин, листы, колонки. Снимок — сама книга уже закрыта
    /// и файл не удерживается.
    /// </summary>
    /// <param name="ShopName">Магазин, определённый по заголовкам; <c>null</c> — ни один шаблон не подошёл.</param>
    public record FileDetails(
        string Path,
        string FileName,
        string? ShopName,
        IReadOnlyList<SheetDetails> Sheets
    );
}
