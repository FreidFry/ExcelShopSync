using System.Globalization;
using Core.Properties;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static class ExcelRangeExtensions
    {
        public static string? GetArticle(this ExcelWorksheet worksheet, int row, int needColumn) =>
            worksheet.GetString(row, needColumn);

        public static string? GetString(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var cell = worksheet.Cells[row, needColumn];

            if (cell.Merge)
            {
                string mergedAddress = worksheet.MergedCells[cell.Start.Row, cell.Start.Column];

                var firstCell = worksheet.Cells[
                    new ExcelAddress(mergedAddress).Start.Row,
                    new ExcelAddress(mergedAddress).Start.Column
                ];
                return firstCell.Value?.ToString();
            }
            return cell.Value?.ToString();
        }

        public static decimal? GetDecimal(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            var stringValue = worksheet.GetString(row, needColumn);
            if (string.IsNullOrEmpty(stringValue))
                return null;

            return GetDecimalWithString(stringValue);
        }

        internal static decimal? GetDecimalWithString(string decimalString) =>
            GetDecimalWithString(decimalString, ProductProcessingOptions.ShouldRoundPrices);

        internal static decimal? GetDecimalWithString(string decimalString, bool manualRound)
        {
            try
            {
                var normalizedValue = decimalString.Replace(',', '.');
                decimal.TryParse(
                    normalizedValue,
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var value
                );
                if (value < 0)
                    return null;

                if (manualRound)
                    return RoundDecimal(value, 0);
                return RoundDecimal(value, 2);
            }
            catch
            {
                return null;
            }
        }

        public static decimal? GetDiscount(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            try
            {
                var stringValue = worksheet.GetString(row, needColumn);
                if (string.IsNullOrEmpty(stringValue))
                    return null;

                return GetDecimalWithString(stringValue, true);
            }
            catch
            {
                return null;
            }
        }

        public static decimal? GetQuantity(this ExcelWorksheet worksheet, int row, int needColumn)
        {
            try
            {
                var stringValue = worksheet.GetString(row, needColumn);
                if (string.IsNullOrEmpty(stringValue))
                    return null;
                var normalizedValue = stringValue.Replace(',', '.');
                decimal.TryParse(
                    normalizedValue,
                    NumberStyles.Any,
                    CultureInfo.InvariantCulture,
                    out var value
                );
                return RoundDecimal(value, 2);
            }
            catch
            {
                return null;
            }
        }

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
            var value = worksheet.GetString(row, needColumn);
            if (string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(format))
                return null;
            return DateFromString(value, format);
        }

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
