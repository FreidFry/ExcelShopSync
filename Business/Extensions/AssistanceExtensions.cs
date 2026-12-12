using System.Globalization;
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
                worksheet.SetMergedValue(row, column, value);
        }

        public static void WriteCell(this IExcelSheet sheet, int row, int column, decimal value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetDecimal(row, column) != value)
                worksheet.SetMergedValue(row, column, value);
        }

        /// <summary>Пишет статус наличия; число в ячейке (1/0) остаётся числом, а не текстом.</summary>
        public static void WriteStatus(this IExcelSheet sheet, int row, int column, string value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetString(row, column) == value)
                return;
            var isNumber = worksheet.GetValueCell(row, column).Value is double or decimal or int or long;
            if (
                isNumber
                && decimal.TryParse(
                    value,
                    NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out var number
                )
            )
                worksheet.SetMergedValue(row, column, number);
            else
                worksheet.SetMergedValue(row, column, value);
        }

        /// <summary>
        /// Пишет дату, если в ячейке не та же: в ячейку с форматом даты — настоящую дату Excel (вид задаёт сама ячейка),
        /// в остальные — текст в формате магазина.
        /// </summary>
        public static void WriteDate(this IExcelSheet sheet, int row, int column, DateTime date, string format)
        {
            // Не в культуре программы: у неё свои разделители, и «dd/MM/yyyy» превращалось в «05.03.2026».
            var text = date.ToString(format, CultureInfo.InvariantCulture);
            var worksheet = sheet.GetWorksheet();
            var current = worksheet.GetDate(row, column, format);
            if (current?.ToString(format, CultureInfo.InvariantCulture) == text)
                return;
            if (worksheet.IsDate(row, column))
                worksheet.SetMergedValue(row, column, date);
            else
                sheet.WriteCell(row, column, text);
        }

        /// <summary>
        /// Пишет скидку только числом, без знака «%», даже если раньше в ячейке был текст «15%».
        /// В ячейке с процентным форматом число — доля: 15 Excel показал бы как 1500%.
        /// </summary>
        public static void WriteDiscount(this IExcelSheet sheet, int row, int column, decimal value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetDiscountNumber(row, column) != value)
                worksheet.SetMergedValue(row, column, worksheet.IsPercent(row, column) ? value / 100 : value);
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

        private static void SetMergedValue(
            this ExcelWorksheet worksheet,
            int row,
            int column,
            object value
        )
        {
            // Значение объединения задаёт его первая ячейка, остальные всегда пустые.
            if (worksheet.IsHiddenByMerge(row, column))
                return;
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
