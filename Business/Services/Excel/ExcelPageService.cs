using Business.Extensions;
using Core.Interfaces.Excel;

namespace Business.Services.Excel
{
    public class ExcelPageService : IExcelPageService
    {
        public string[] GetWorksheetHeaders(IExcelSheet sheet)
        {
            var excelSheet = sheet.GetWorksheet();

            var dimension = excelSheet.Dimension;
            var firstRow = dimension.Start.Row;
            var firstColumn = dimension.Start.Column;
            var lastColumn = dimension.End.Column;

            var row = excelSheet.Cells[firstRow, firstColumn, firstRow, lastColumn];

            var values = row.Where(cell => !string.IsNullOrWhiteSpace(cell.Value?.ToString()))
                .Select(cell => cell.Value?.ToString())
                .ToList();

            return new string[] { };
        }
    }
}
