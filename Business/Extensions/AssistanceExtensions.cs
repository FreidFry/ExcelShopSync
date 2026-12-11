using Core.Consts;
using Core.Exceptions;
using Core.Interfaces.Excel;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using Color = System.Drawing.Color;

namespace Business.Extensions
{
    public static class AssistanceExtensions
    {
        /// <summary>
        /// Колонка артикула и колонка <paramref name="columnName"/>. <c>(0, 0)</c>, если нужной колонки на листе нет —
        /// тогда лист пропускается (см. <see cref="AnyIsNullOrEmpty"/>).
        /// </summary>
        public static (int articleColumn, int neededColumn) InitialHeadersTuple(
            this IExcelSheet page,
            string columnName
        )
        {
            if (
                page.MappedHeaders == null
                || page.MappedHeaders.IsNullOrEmpty()
                || !page.MappedHeaders.ContainsKey(columnName)
            )
                return (0, 0);

            var article = page.FindColumnInHeaders(ConstColumn.Article);
            var needColumn = page.FindColumnInHeaders(columnName);

            return (article, needColumn);
        }

        public static int InitialHeadersTuple(this IExcelSheet page)
        {
            if (page.MappedHeaders == null || page.MappedHeaders.IsNullOrEmpty())
                return 0;

            return page.FindColumnInHeaders(ConstColumn.Article);
        }

        public static int InitialNeedColumn(this IExcelSheet page, string columnName)
        {
            if (page.MappedHeaders == null || page.MappedHeaders.IsNullOrEmpty())
                return 0;

            return page.FindColumnInHeaders(columnName);
        }

        private static int FindColumnInHeaders(this IExcelSheet page, string columnName)
        {
            if (page.MappedHeaders == null || page.MappedHeaders.IsNullOrEmpty())
                throw new ShopDataException(
                    $"page \"{page.SheetName}\" - \"{columnName}\" not found! Please check your file."
                );
            page.MappedHeaders.TryGetValue(columnName, out var value);
            return value;
        }

        public static bool AnyIsNullOrEmpty(this (int, int) tuple) =>
            tuple.Item1 is 0 || tuple.Item2 is 0;

        /// <summary>
        /// Пишет значение, только если оно отличается от текущего, и подсвечивает ячейку —
        /// так пользователь видит в файле, что именно поменялось.
        /// </summary>
        public static void WriteCell(this IExcelSheet sheet, int row, int column, string value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetString(row, column) != value)
                sheet.SetValue(worksheet, row, column, value);
        }

        public static void WriteCell(this IExcelSheet sheet, int row, int column, decimal value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetDecimal(row, column) != value)
                sheet.SetValue(worksheet, row, column, value);
        }

        /// <summary>Ячейка внутри объединения, но не левая верхняя: записанное в неё Excel не показывает.</summary>
        public static bool IsHiddenByMerge(this ExcelWorksheet worksheet, int row, int column)
        {
            var address = worksheet.MergedCells[row, column];
            if (address == null)
                return false;
            var start = new ExcelAddress(address).Start;
            return start.Row != row || start.Column != column;
        }

        private static void SetValue(
            this IExcelSheet sheet,
            ExcelWorksheet worksheet,
            int row,
            int column,
            object value
        )
        {
            if (worksheet.IsHiddenByMerge(row, column))
            {
                sheet.BlockedCells.Add((row, column));
                return;
            }
            worksheet.Cells[row, column].Value = value;
            worksheet.ChangeCellColor(row, column);
        }

        // Жёлтый — изменено в этом запуске. Если ячейка уже жёлтая (изменена другой операцией
        // этого же запуска), красим в зелёный: видно, что значение перезаписывалось дважды.
        private static void ChangeCellColor(this ExcelWorksheet worksheet, int row, int column)
        {
            worksheet.Cells[row, column].Style.Fill.PatternType = ExcelFillStyle.Solid;

            worksheet
                .Cells[row, column]
                .Style.Fill.BackgroundColor.SetColor(
                    worksheet.Cells[row, column].Style.Fill.BackgroundColor.Rgb == "FFFFFF00"
                        ? Color.Green
                        : Color.Yellow
                );
        }
    }
}
