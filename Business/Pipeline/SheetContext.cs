using Business.Extensions;
using Core.Entity;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using OfficeOpenXml;

namespace Business.Pipeline
{
    /// <summary>Лист целевого файла во время прохода: общее для всех задач — колонки, шаблон магазина, поиск товара.</summary>
    public sealed class SheetContext(
        IExcelFile file,
        IExcelSheet page,
        IProductStorage productStorage,
        IDatabaseSearcher databaseSearcher,
        IShopStorage shopStorage,
        RunTimings timings
    )
    {
        // Хранилище отдаёт копию шаблона на каждый запрос.
        private readonly Lazy<ShopTemplate?> _template = new(() => shopStorage.GetShopMapping(file.ShopName ?? string.Empty));

        public IExcelFile File => file;

        public IExcelSheet Page => page;

        public ExcelWorksheet Worksheet { get; } = page.GetWorksheet();

        /// <summary>Магазин файла. Файлы с неузнанным магазином в проход не попадают.</summary>
        public string ShopName => file.ShopName ?? string.Empty;

        public ShopTemplate? Template => _template.Value;

        public int ArticleColumn { get; } = page.InitialHeadersTuple();

        /// <summary>Есть ли на листе узнанные колонки и хоть одна ячейка.</summary>
        public bool HasData => Page.MappedHeaders is { Count: > 0 } && Worksheet?.Dimension != null;

        /// <summary>Номер логической колонки (<c>ConstColumn</c>) или 0, если её на листе нет.</summary>
        public int Column(string name) => Page.InitialNeedColumn(name);

        /// <summary>Основной артикул по связям; нет связи — тот же артикул.</summary>
        public string GetMasterArticle(string article) => databaseSearcher.SearchProduct(ShopName, article);

        /// <summary>Артикулы этого магазина, у которых есть связь.</summary>
        public IEnumerable<string> GetLinkedArticles() => databaseSearcher.GetLinkedArticles(ShopName);

        /// <summary>Товар из источников по артикулу этого магазина.</summary>
        public Product? FindProduct(string article) =>
            timings.Measure(RunTimings.ProductSearch, () => productStorage.FindProduct(GetMasterArticle(article)));

        /// <summary>
        /// Строки листа по порядку. Обычно в группе одна строка. Строки, у которых есть общая объединённая ячейка,
        /// идут одной группой: задачи видят в ней значения друг друга, и наценка на первой строке не должна
        /// случиться раньше переноса цены на второй.
        /// </summary>
        public IEnumerable<IReadOnlyList<RowContext>> GetRowGroups()
        {
            var lastRows = GetMergeEnds();
            List<RowContext> group = [];
            var end = 0;
            foreach (var row in Worksheet.GetFullRowRangeWithoutFirstRow())
            {
                group.Add(new RowContext(this, row));
                end = Math.Max(end, lastRows.GetValueOrDefault(row));
                if (row < end)
                    continue;
                yield return group;
                group = [];
            }
            if (group.Count > 0)
                yield return group;
        }

        // Первая строка объединения → последняя.
        private Dictionary<int, int> GetMergeEnds()
        {
            Dictionary<int, int> ends = [];
            // Объединение может начаться ещё в шапке.
            var firstRow = Worksheet.GetHeaderRow() + 1;
            foreach (var address in Worksheet.MergedCells)
            {
                // На месте снятых объединений EPPlus оставляет пустые адреса.
                if (string.IsNullOrEmpty(address))
                    continue;
                var range = new ExcelAddress(address);
                if (range.Start.Row == range.End.Row)
                    continue;
                var start = Math.Max(range.Start.Row, firstRow);
                ends[start] = Math.Max(ends.GetValueOrDefault(start), range.End.Row);
            }
            return ends;
        }
    }
}
