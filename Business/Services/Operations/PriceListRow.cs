using Core.Entity;

namespace Business.Services.Operations
{
    /// <summary>Строка прайс-листа, прочитанного по заголовкам.</summary>
    /// <param name="StartsBlock">Первая строка шапки: выше были данные или ничего; остальные строки шапки — её продолжение.</param>
    /// <param name="Pairs">Колонки, действующие с этой строки.</param>
    /// <param name="Products">Товары строки; у строки заголовков их нет.</param>
    public record PriceListRow(
        int Row,
        bool IsHeader,
        bool StartsBlock,
        IReadOnlyList<ColumnPair> Pairs,
        IReadOnlyList<(string Article, ColumnPair Columns)> Products
    );
}
