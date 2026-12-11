using Business.Extensions;
using Core.Interfaces.Excel;

namespace Business.Services.Excel
{
    public class ExcelPageService : IExcelPageService
    {
        public string[] GetWorksheetHeaders(IExcelSheet sheet)
        {
            var excelSheet = sheet.GetWorksheet();

            // У пустого листа нет Dimension.
            var dimension = excelSheet.Dimension;
            if (dimension == null)
                return [];

            var firstRow = excelSheet.GetHeaderRow();
            var row = excelSheet.Cells[firstRow, dimension.Start.Column, firstRow, dimension.End.Column];

            // Повторы убираем: в шаблоне магазина заголовки хранятся множеством.
            return
            [
                .. row.Select(cell => cell.Value?.ToString()?.Trim())
                    .Where(value => !string.IsNullOrWhiteSpace(value))
                    .Select(value => value!)
                    .Distinct(),
            ];
        }
    }
}
