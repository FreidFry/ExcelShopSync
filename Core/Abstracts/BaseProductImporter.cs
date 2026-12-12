using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Reports;

namespace Core.Abstracts
{
    /// <summary>
    /// Общий каркас загрузки товаров из файла-источника: определяет шаблон магазина по имени файла
    /// и отдаёт каждый лист наследнику. Шаблон живёт только на время одного файла.
    /// </summary>
    public abstract class BaseProductImporter(IShopStorage shopStorage, ILogger logger)
    {
        protected ShopTemplate? ShopTemplate;

        protected string? ShopName = string.Empty;

        protected IExcelFile? SourceFile { get; private set; }

        private IReadOnlySet<string> _columns = new HashSet<string>();

        /// <summary>Нужна ли колонка выбранным задачам: значения остальных не читаются.</summary>
        protected bool Reads(string column) => _columns.Contains(column);

        public void FetchAllProducts(IExcelFile file, IReadOnlySet<string> columns)
        {
            _columns = columns;
            SourceFile = file;
            ShopName = file.ShopName;
            if (!string.IsNullOrWhiteSpace(ShopName))
                ShopTemplate = shopStorage.GetShopMapping(ShopName);
            if (file.SheetList == null)
                return;
            foreach (var page in file.SheetList)
            {
                logger.Log($"{page.SheetName}");
                ProcessPage(page);
            }
            ShopTemplate = null;
        }

        protected abstract void ProcessPage(IExcelSheet page);

        protected Product CreateProduct(string article, string sheetName, int row) =>
            new()
            {
                Article = article,
                Source = new(SourceFile?.FileLocation ?? string.Empty, SourceFile?.FileName ?? string.Empty, sheetName, row),
            };

        /// <summary>
        /// Записи для «Пропущено» о повторе артикула: значения, которые отличаются от взятых из первой строки
        /// и потому не используются. Полные повторы не показываем.
        /// </summary>
        protected IEnumerable<SkippedRow> CompareDuplicate(Product? first, Product second, string sheetName, int row)
        {
            if (first == null)
                yield break;

            (string Column, object? Used, object? Ignored)[] values =
            [
                (ConstColumn.Price, first.Price, second.Price),
                (ConstColumn.Quantity, first.Quantity, second.Quantity),
                (ConstColumn.Availability, first.Availability, second.Availability),
                (ConstColumn.Discount, first.Discount, second.Discount),
                (ConstColumn.DiscountFrom, first.DiscountFrom, second.DiscountFrom),
                (ConstColumn.DiscountTo, first.DiscountTo, second.DiscountTo),
            ];
            foreach (var (column, used, ignored) in values)
                if (ignored != null && !ignored.Equals(used))
                    yield return CreateSkipped(
                        sheetName,
                        row,
                        second.Article,
                        column,
                        ignored.ToString(),
                        SkipReason.DuplicateArticle
                    );
        }

        /// <summary>Запись для «Пропущено» о значении текущего файла, которое не удалось прочитать.</summary>
        protected SkippedRow CreateSkipped(
            string sheetName,
            int row,
            string article,
            string column,
            string? value,
            SkipReason reason
        ) =>
            new(
                SourceFile?.FileLocation ?? string.Empty,
                SourceFile?.FileName ?? string.Empty,
                sheetName,
                row,
                article,
                column,
                value,
                reason
            );
    }
}
