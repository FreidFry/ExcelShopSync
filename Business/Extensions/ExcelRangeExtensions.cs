using System.Globalization;
using System.Text.RegularExpressions;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static partial class ExcelRangeExtensions
    {
        // «1,200» — то ли 1200 с разделителем тысяч, то ли 1.2: угадывать нельзя, цена изменилась бы в тысячу раз.
        [GeneratedRegex(@"^[1-9]\d{0,2}[.,]\d{3}$")]
        private static partial Regex AmbiguousNumber();

        // Разряды через пробел (в том числе неразрывный): «1 200», «1 200,50».
        [GeneratedRegex(@"^\d{1,3}(\s\d{3})+([.,]\d+)?$")]
        private static partial Regex GroupedNumber();

        // Только гривна: сумма в другой валюте — это другая цена, такую не переносим.
        [GeneratedRegex(@"\s*(грн|uah|₴|шт)\.?$", RegexOptions.IgnoreCase)]
        private static partial Regex Unit();

        [GeneratedRegex("^0{2,}$")]
        private static partial Regex ZerosFormat();

        // Знак % в кавычках или после «\» — просто надпись: число он на 100 не умножает.
        [GeneratedRegex(@"""[^""]*""|\\.")]
        private static partial Regex FormatLiteral();

        /// <summary>
        /// Артикул или <c>null</c>, если ячейка пустая. Пустая строка (результат формулы), пробелы и ошибка формулы
        /// (#N/A) — тоже не артикул: иначе строки без артикула «находили» бы друг друга.
        /// </summary>
        public static string? GetArticle(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetRawValue(row, needColumn) is { } value and not ExcelErrorValue
            // Не в культуре программы: число 10.5 стало бы «10,5» и не совпало бы с текстом «10.5».
            && Convert.ToString(value, CultureInfo.InvariantCulture) is { } article
            && !string.IsNullOrWhiteSpace(article)
                ? article
                : null;

        /// <summary>
        /// Как Excel показывает артикул, если нули впереди рисует только формат ячейки (в ней число 123, видно 00123);
        /// <c>null</c> — таких нулей нет.
        /// </summary>
        internal static string? GetHiddenZeros(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var cell = worksheet.GetValueCell(row, needColumn);
            if (cell.Value is not (double or decimal or int or long) || !ZerosFormat().IsMatch(cell.Style.Numberformat.Format ?? ""))
                return null;
            var shown = Convert.ToDecimal(cell.Value).ToString(cell.Style.Numberformat.Format, CultureInfo.InvariantCulture);
            return shown != worksheet.GetString(row, needColumn) ? shown : null;
        }

        public static string? GetString(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetRawValue(row, needColumn)?.ToString();

        private static object? GetRawValue(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetValueCell(row, needColumn).Value;

        internal static ExcelRange GetValueCell(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var cell = worksheet.Cells[row, needColumn];

            // У объединённой ячейки значение хранится только в левой верхней.
            if (cell.Merge)
            {
                string mergedAddress = worksheet.MergedCells[cell.Start.Row, cell.Start.Column];

                return worksheet.Cells[
                    new ExcelAddress(mergedAddress).Start.Row,
                    new ExcelAddress(mergedAddress).Start.Column
                ];
            }
            return cell;
        }

        public static decimal? GetDecimal(
            this ExcelWorksheet worksheet,
            int row,
            int needColumn,
            bool roundToInteger = false
        )
        {
            return ToNonNegative(worksheet.GetNumber(row, needColumn), roundToInteger);
        }

        /// <summary>Цена без округления: его делает запись, иначе наценка считалась бы от уже округлённой цены.</summary>
        internal static decimal? GetPrice(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetNumber(row, needColumn) is { } price and >= 0 ? price : null;

        /// <summary>
        /// Число из ячейки или <c>null</c>, если там не число. Настоящие числа берутся как есть:
        /// их текст зависит от языка программы и выглядел бы как неоднозначный.
        /// </summary>
        internal static decimal? GetNumber(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var value = worksheet.GetRawValue(row, needColumn);
            try
            {
                return value switch
                {
                    null => null,
                    double or float or decimal or int or long or short or byte => Convert.ToDecimal(value),
                    _ => ParseNumber(value.ToString()),
                };
            }
            catch (OverflowException)
            {
                return null;
            }
        }

        internal static decimal? ParseNumber(string? text)
        {
            var trimmed = Unit().Replace(text?.Trim() ?? string.Empty, string.Empty);
            if (trimmed.Length == 0 || AmbiguousNumber().IsMatch(trimmed))
                return null;
            if (GroupedNumber().IsMatch(trimmed))
                trimmed = string.Concat(trimmed.Where(c => !char.IsWhiteSpace(c)));

            // Текст, который не разбирается как число, — это «нет значения», а не 0:
            // иначе, например, наценка записала бы 0 в колонку старой цены.
            return decimal.TryParse(
                trimmed.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out var value
            )
                ? value
                : null;
        }

        // Отрицательная цена, скидка или количество — ошибка в данных, не переносим.
        private static decimal? ToNonNegative(decimal? value, bool roundToInteger) =>
            value is { } number and >= 0 ? RoundDecimal(number, roundToInteger ? 0 : 2) : null;

        internal static decimal? GetDecimalWithString(string decimalString, bool manualRound) =>
            ToNonNegative(ParseNumber(decimalString), manualRound);

        public static decimal? GetDiscount(this ExcelWorksheet worksheet, int row, int needColumn) =>
            ToNonNegative(worksheet.GetDiscountNumber(row, needColumn), roundToInteger: true);

        /// <summary>
        /// Скидка в процентах. В ячейке с процентным форматом Excel хранит долю (15% — это 0.15), а магазины
        /// пишут и «15%» текстом: оба вида означают 15.
        /// </summary>
        internal static decimal? GetDiscountNumber(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var value = worksheet.GetRawValue(row, needColumn);
            if (value is string text)
                return ParseNumber(text.TrimEnd().TrimEnd('%'));
            return worksheet.IsPercent(row, needColumn)
                ? worksheet.GetNumber(row, needColumn) * 100
                : worksheet.GetNumber(row, needColumn);
        }

        internal static bool IsPercent(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetValueCell(row, needColumn).Style.Numberformat.Format is { } format
            && FormatLiteral().Replace(format, string.Empty).Contains('%');

        // Цвет и язык в формате: в «[Red]» и «[$USD]» тоже есть «d».
        [GeneratedRegex(@"\[[^\]]*\]")]
        private static partial Regex FormatSection();

        /// <summary>
        /// Ячейка с форматом даты: в ней настоящая дата Excel или пусто. Дата, записанная в такую ячейку текстом, — не
        /// в счёт: магазин хранит даты строками.
        /// </summary>
        internal static bool IsDate(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var cell = worksheet.GetValueCell(row, needColumn);
            return cell.Value is DateTime
                || cell.Value is null or double
                    && cell.Style.Numberformat.Format is { } format
                    && FormatSection().Replace(FormatLiteral().Replace(format, string.Empty), string.Empty).IndexOfAny(['d', 'D', 'y', 'Y']) >= 0;
        }

        public static decimal? GetQuantity(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetDecimal(row, needColumn);

        public static decimal RoundDecimal(decimal value, int numbersAfterDot)
        {
            return Math.Round(value, numbersAfterDot, MidpointRounding.AwayFromZero);
        }

        public static DateTime? GetDate(
            this ExcelWorksheet worksheet,
            int row,
            int needColumn,
            string? format
        )
        {
            var raw = worksheet.GetRawValue(row, needColumn);
            // Настоящая дата Excel: формат из шаблона нужен только для дат, записанных текстом.
            if (raw is DateTime date)
                return date;

            var value = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(format))
                return null;
            return DateFromString(value, format) ?? FromExcelSerial(raw);
        }

        // Дату с нестандартным оформлением EPPlus отдаёт порядковым номером дня. Пределы (2000–2100 годы)
        // отсекают обычные числа, случайно оказавшиеся в колонке.
        private static DateTime? FromExcelSerial(object? value) =>
            value is double and >= 36526 and < 73416 ? DateTime.FromOADate((double)value) : null;

        internal static DateTime? DateFromString(string? dateString, string? format)
        {
            if (
                DateTime.TryParseExact(
                    dateString,
                    format,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var date
                )
            )
                return date;
            return null;
        }
    }
}
