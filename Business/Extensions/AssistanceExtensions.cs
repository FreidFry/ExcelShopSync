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
                sheet.SetValue(worksheet, row, column, value);
        }

        public static void WriteCell(this IExcelSheet sheet, int row, int column, decimal value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetDecimal(row, column) != value)
                sheet.SetValue(worksheet, row, column, value);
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
                sheet.SetValue(worksheet, row, column, number);
            else
                sheet.SetValue(worksheet, row, column, value);
        }

        /// <summary>
        /// Пишет дату в формате магазина, если в ячейке не та же дата: настоящая дата Excel с тем же значением
        /// остаётся датой, а не превращается в текст.
        /// </summary>
        public static void WriteDate(this IExcelSheet sheet, int row, int column, DateTime date, string format)
        {
            // Не в культуре программы: у неё свои разделители, и «dd/MM/yyyy» превращалось в «05.03.2026».
            var text = date.ToString(format, CultureInfo.InvariantCulture);
            var current = sheet.GetWorksheet().GetDate(row, column, format);
            if (current?.ToString(format, CultureInfo.InvariantCulture) != text)
                sheet.WriteCell(row, column, text);
        }

        /// <summary>Пишет скидку в том же виде, в каком её хранит ячейка: долей для процентного формата, «15%» для текста.</summary>
        public static void WriteDiscount(this IExcelSheet sheet, int row, int column, decimal value)
        {
            var worksheet = sheet.GetWorksheet();
            if (worksheet.GetDiscountNumber(row, column) == value)
                return;
            if (worksheet.Cells[row, column].Value is string text && text.TrimEnd().EndsWith('%'))
                sheet.SetValue(worksheet, row, column, value.ToString(CultureInfo.InvariantCulture) + "%");
            else
                sheet.SetValue(worksheet, row, column, worksheet.IsPercent(row, column) ? value / 100 : value);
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
                sheet.BlockedCells.Add(new (row, column));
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
