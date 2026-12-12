using Business.Extensions;

namespace Tests.Extensions
{
    public class ExcelRangeExtensionsTest
    {
        [Theory]
        [InlineData("10000", false, 10000)]
        [InlineData("10000,45623", false, 10000.46)]
        [InlineData("10000.45623", true, 10000)]
        [InlineData("10000.45623 ", true, 10000)]
        [InlineData("0,125", false, 0.13)]
        [InlineData("1234.500", false, 1234.5)]
        public void GetDecimalWithString(string input, bool roundPrice, decimal expected)
        {
            var result = ExcelRangeExtensions.GetDecimalWithString(input, roundPrice);

            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("-10000.45623 ", true, null)]
        [InlineData("-10000.45623 ", false, null)]
        // Тысяча двести или один и две десятых — непонятно.
        [InlineData("1,200", false, null)]
        [InlineData(" 12.345", false, null)]
        public void GetDecimalWithString_NullReturn(
            string input,
            bool roundPrice,
            decimal? expected
        )
        {
            var result = ExcelRangeExtensions.GetDecimalWithString(input, roundPrice);

            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData("2001 23 11 15 06 11", "yyyy dd MM HH mm ss", 2001, 11, 23, 15, 06, 11)]
        [InlineData("2001.23.11.15.06.11", "yyyy.dd.MM.HH.mm.ss", 2001, 11, 23, 15, 06, 11)]
        public void GetData(
            string dataString,
            string format,
            int year,
            int month,
            int day,
            int hour,
            int minute,
            int second
        )
        {
            var expected = new DateTime(year, month, day, hour, minute, second);
            var result = ExcelRangeExtensions.DateFromString(dataString, format);
            Assert.Equal(expected, result);
        }

        // Раньше строки с ошибкой формулы «находили» друг друга как товар #N/A.
        [Fact]
        public void GetArticle_FormulaError_IsNotArticle()
        {
            using var package = new OfficeOpenXml.ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("S");
            sheet.Cells[1, 1].Formula = "1/0";
            OfficeOpenXml.CalculationExtension.Calculate(sheet);
            Assert.IsType<OfficeOpenXml.ExcelErrorValue>(sheet.Cells[1, 1].Value);

            Assert.Null(sheet.GetArticle(1, 1));
        }

        [Theory]
        [InlineData(0.15, "0%", 15)]
        [InlineData(0.155, "0.0%", 16)]
        [InlineData(15d, "0\"%\"", 15)]
        [InlineData(15d, "0\\%", 15)]
        [InlineData("15 %", "General", 15)]
        [InlineData("много", "General", null)]
        public void GetDiscount_UnderstandsPercents(object value, string format, int? expected)
        {
            using var package = new OfficeOpenXml.ExcelPackage();
            var cell = package.Workbook.Worksheets.Add("S").Cells[1, 1];
            cell.Value = value;
            cell.Style.Numberformat.Format = format;

            Assert.Equal(expected, package.Workbook.Worksheets.First().GetDiscount(1, 1));
        }

        // Раньше настоящая дата Excel превращалась в текст и не совпадала с форматом шаблона.
        [Fact]
        public void GetDate_ReadsExcelDatesAndText()
        {
            using var package = new OfficeOpenXml.ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("S");
            var date = new DateTime(2026, 3, 5);
            sheet.Cells[1, 1].Value = date;
            sheet.Cells[1, 2].Value = date.ToOADate();
            sheet.Cells[1, 3].Value = " 05/03/2026 ";
            sheet.Cells[1, 4].Value = 100d;
            sheet.Cells[1, 5].Value = "завтра";

            for (var column = 1; column <= 3; column++)
                Assert.Equal(date, sheet.GetDate(1, column, "dd/MM/yyyy"));
            Assert.Equal(date, sheet.GetDate(1, 1, null));
            Assert.Null(sheet.GetDate(1, 4, "dd/MM/yyyy"));
            Assert.Null(sheet.GetDate(1, 5, "dd/MM/yyyy"));
        }
    }
}
