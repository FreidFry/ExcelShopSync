using Business.Extensions;
using Core.Interfaces.Excel;
using Core.Reports;
using OfficeOpenXml.Style;

namespace Business.Services.Reports
{
    /// <summary>
    /// Подсвечивает в файлах магазина ячейки артикулов, которых нет в источниках,
    /// чтобы их было видно прямо в Excel. Цвет отличается от жёлтого/зелёного,
    /// которыми отмечаются изменённые ячейки.
    /// </summary>
    public static class MissingHighlighter
    {
        public static readonly System.Drawing.Color Color = System.Drawing.Color.FromArgb(0xFF, 0xC7, 0xCE);

        /// <returns>Сколько ячеек подсвечено.</returns>
        public static int Apply(RunReport report, IEnumerable<IExcelFile> targets)
        {
            var missing = report
                .Skipped.Where(s => s.Reason == SkipReason.NotFoundInSource)
                .ToLookup(s => (s.FilePath, s.SheetName));
            if (missing.Count == 0)
                return 0;

            var count = 0;
            foreach (var file in targets)
            foreach (var sheet in file.SheetList ?? [])
            {
                var rows = missing[(file.FileLocation, sheet.SheetName)].ToList();
                if (rows.Count == 0)
                    continue;
                var articleColumn = sheet.InitialHeadersTuple();
                if (articleColumn == 0)
                    continue;

                var worksheet = sheet.GetWorksheet();
                foreach (var row in rows)
                {
                    var fill = worksheet.Cells[row.Row, articleColumn].Style.Fill;
                    fill.PatternType = ExcelFillStyle.Solid;
                    fill.BackgroundColor.SetColor(Color);
                    count++;
                }
            }
            return count;
        }
    }
}
