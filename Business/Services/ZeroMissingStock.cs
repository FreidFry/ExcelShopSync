using Business.Extensions;
using Business.Pipeline;
using Core.Consts;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using Core.Operations;
using OfficeOpenXml;

namespace Business.Services
{
    /// <summary>
    /// «Обнулить отсутствующие»: товарам магазина, которых нет ни в одном источнике,
    /// ставит наличие «нет в наличии» (значение OutOfStock из карты наличия магазина)
    /// и количество 0. Иначе снятый поставщиком товар продолжает продаваться.
    /// Идёт после переноса наличия и количества, чтобы не зависеть от порядка флажков.
    /// </summary>
    public class ZeroMissingStock(
        IProductStorage productStorage,
        IFileStorage fileStorage,
        ILocalizationService localizationService,
        RunQuestions questions
    ) : ISyncOperation
    {
        private const string ReportResource = "RunReport";

        // В маленьком файле и пара товаров — большая доля: о ней незачем спрашивать.
        private const int MassRemovalMin = 10;
        private const int MassRemovalPercent = 30;

        private readonly Dictionary<IExcelFile, FileStats> _files = [];

        public static OperationInfo Info { get; } =
            new(OperationIds.ZeroMissingStock, "MainWindow.ZeroMissingStock")
            {
                RunAfter = [OperationIds.SyncAvailability, OperationIds.SyncQuantities],
                DescriptionKey = "MainWindow.ZeroMissingStockHint",
                Columns = [ConstColumn.Availability, ConstColumn.Quantity],
                ParentIds = [OperationIds.FindMissingProducts],
                SubTitleKey = "MainWindow.ZeroMissingStockOption",
                SummaryKey = "MainWindow.SummaryOutOfStock",
            };

        public List<string> Errors { get; } = [];

        public bool ReportsEmptySources => true;

        public bool Start()
        {
            // Без источников «отсутствующими» оказались бы все товары — обнулять весь магазин нельзя.
            if (fileStorage.Source.Count == 0)
            {
                Errors.Add(localizationService.GetString(ReportResource, "ZeroMissingNoSource"));
                return false;
            }

            // То же, если источник не удалось прочитать: его товары ошибочно считались бы отсутствующими.
            if (productStorage.EmptySources.Count > 0)
            {
                Errors.Add(
                    string.Format(
                        localizationService.GetString(ReportResource, "ZeroMissingEmptySource"),
                        string.Join(", ", productStorage.EmptySources)
                    )
                );
                return false;
            }
            return true;
        }

        public Action<RowContext>? OpenSheet(SheetContext sheet)
        {
            if (!_files.TryGetValue(sheet.File, out var stats))
                _files[sheet.File] = stats = new FileStats();

            var (page, worksheet) = (sheet.Page, sheet.Worksheet);
            var availabilityColumn = sheet.Column(ConstColumn.Availability);
            var quantityColumn = sheet.Column(ConstColumn.Quantity);
            var outOfStock = sheet.Template?.AvailabilityMap.GetValueOrDefault(ConstAvailability.OutOfStock);

            // Колонка наличия есть, но в шаблоне магазина не задано, как пишется «нет в наличии»:
            // сообщаем один раз на файл и обнуляем только количество.
            if (availabilityColumn > 0 && string.IsNullOrEmpty(outOfStock))
            {
                if (!stats.ReportedNoValue)
                    Errors.Add(
                        string.Format(
                            localizationService.GetString(ReportResource, "ZeroMissingNoOutOfStock"),
                            sheet.File.FileName,
                            sheet.ShopName
                        )
                    );
                stats.ReportedNoValue = true;
                availabilityColumn = 0;
            }

            if (availabilityColumn == 0 && quantityColumn == 0)
                return null;

            return row =>
            {
                // Строки без артикула не трогаем: это может быть что угодно, не только товар.
                if (row.Article == null)
                    return;

                stats.Total++;
                if (row.Product != null)
                    return;

                var before = Values();
                if (availabilityColumn > 0 && CanZero(availabilityColumn))
                    page.WriteStatus(row.Number, availabilityColumn, outOfStock!);
                if (quantityColumn > 0 && CanZero(quantityColumn))
                    page.WriteCell(row.Number, quantityColumn, 0m);
                // Снятые в прошлый раз не считаем: иначе о них спрашивали бы при каждом запуске.
                if (Values() != before)
                    stats.Removed++;

                (string?, string?) Values() =>
                    (
                        availabilityColumn > 0 ? worksheet.GetString(row.Number, availabilityColumn) : null,
                        quantityColumn > 0 ? worksheet.GetString(row.Number, quantityColumn) : null
                    );

                // Ячейка объединена со строкой товара, который в источнике есть: обнулять её нельзя.
                bool CanZero(int column) => !IsSharedWithFound(sheet, row.Number, column);
            };
        }

        /// <summary>
        /// Если в каком-то файле с наличия снята заметная часть товаров, часто это значит,
        /// что загружен не тот или неполный источник.
        /// </summary>
        public void AfterPass()
        {
            var line = localizationService.GetString(ReportResource, "MassRemovalFile");
            var files = _files
                .Where(f => f.Value.Removed >= MassRemovalMin && f.Value.Removed * 100 > f.Value.Total * MassRemovalPercent)
                .Select(f => string.Format(line, f.Key.FileName, f.Value.Removed, f.Value.Total))
                .ToList();
            if (files.Count > 0)
                questions.Confirm(
                    localizationService.GetString(ReportResource, "MassRemovalTitle"),
                    string.Format(localizationService.GetString(ReportResource, "MassRemovalText"), string.Join("\n", files))
                );
        }

        private static bool IsSharedWithFound(SheetContext sheet, int row, int column)
        {
            var address = sheet.Worksheet.MergedCells[row, column];
            if (address == null)
                return false;

            var range = new ExcelAddress(address);
            for (var other = range.Start.Row; other <= range.End.Row; other++)
                if (
                    other != row
                    && sheet.Worksheet.GetArticle(other, sheet.ArticleColumn) is { } article
                    && sheet.FindProduct(article) != null
                )
                    return true;
            return false;
        }

        private sealed class FileStats
        {
            public int Removed { get; set; }

            public int Total { get; set; }

            public bool ReportedNoValue { get; set; }
        }
    }
}
