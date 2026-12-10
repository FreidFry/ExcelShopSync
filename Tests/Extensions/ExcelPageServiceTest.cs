using Business.Services.Excel;
using OfficeOpenXml;

namespace Tests.Extensions
{
    public class ExcelPageServiceTest : IDisposable
    {
        private readonly ExcelPackage _package = new();

        [Fact]
        public void GetWorksheetHeaders_ReturnsFirstRowValues()
        {
            var sheet = _package.Workbook.Worksheets.Add("Sheet1");
            sheet.Cells[1, 1].Value = "Артикул";
            sheet.Cells[1, 3].Value = " Цена ";
            sheet.Cells[1, 4].Value = "Артикул";
            sheet.Cells[2, 1].Value = "A1";

            var headers = new ExcelPageService().GetWorksheetHeaders(new Business.Models.ExcelSheet(sheet));

            Assert.Equal(["Артикул", "Цена"], headers);
        }

        [Fact]
        public void GetWorksheetHeaders_EmptySheet_ReturnsEmpty()
        {
            var sheet = _package.Workbook.Worksheets.Add("Empty");

            var headers = new ExcelPageService().GetWorksheetHeaders(new Business.Models.ExcelSheet(sheet));

            Assert.Empty(headers);
        }

        public void Dispose() => _package.Dispose();
    }
}
