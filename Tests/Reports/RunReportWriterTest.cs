using Business.Services.Reports;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Reports;
using OfficeOpenXml;

namespace Tests.Reports
{
    public class RunReportWriterTest : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("ess-report-").FullName;

        [Fact]
        public void GetReportPath_ExistingFile_DoesNotOverwrite()
        {
            var saved = Path.Combine(_dir, "shop.xlsx");
            var at = new DateTime(2026, 12, 9, 10, 0, 0);
            var first = RunReportWriter.GetReportPath(saved, at);
            File.WriteAllText(first, "x");

            var second = RunReportWriter.GetReportPath(saved, at);

            Assert.NotEqual(first, second);
            Assert.EndsWith("(2).xlsx", second);
        }

        [Fact]
        public void Write_CreatesWorkbookWithChangesSkippedAndErrors()
        {
            var file = new Core.Entity.ExcelFile(Path.Combine(_dir, "shop.xlsx"));
            var report = new RunReport();
            report.Changes.Add(new CellChange(file.FileLocation, file.FileName, "S", 2, "A1", "Price", "100", "150", 50));
            report.Skipped.Add(new SkippedRow(file.FileLocation, file.FileName, "S", 3, "A2", null, null, SkipReason.NotFoundInSource));
            report.Skipped.Add(new SkippedRow(file.FileLocation, file.FileName, "S", 4, "A3", "PriceOld", "x", SkipReason.NotANumber));
            report.Errors.Add("boom");

            var writer = new RunReportWriter(new KeyEchoLocalization());
            var paths = writer.Write(report, new Dictionary<IExcelFile, string> { [file] = file.FileLocation });

            var path = Assert.Single(paths);
            using var package = new ExcelPackage(new FileInfo(path));
            var sheets = package.Workbook.Worksheets;
            Assert.Equal(3, sheets.Count);
            Assert.Equal("A1", sheets["SheetChanges"].Cells[2, 3].Value);
            Assert.Equal(150m, Convert.ToDecimal(sheets["SheetChanges"].Cells[2, 6].Value));
            Assert.Equal("ReasonNotFound", sheets["SheetSkipped"].Cells[2, 6].Value);
            // Внутреннее имя колонки заменяется названием из окна шаблонов.
            Assert.Equal("OldPrice", sheets["SheetSkipped"].Cells[3, 4].Value);
            Assert.Equal("boom", sheets["SheetErrors"].Cells[2, 1].Value);
        }

        [Fact]
        public void Write_EmptyReport_WritesNothing()
        {
            var file = new Core.Entity.ExcelFile(Path.Combine(_dir, "shop.xlsx"));
            var writer = new RunReportWriter(new KeyEchoLocalization());

            var paths = writer.Write(new RunReport(), new Dictionary<IExcelFile, string> { [file] = file.FileLocation });

            Assert.Empty(paths);
        }

        public void Dispose() => Directory.Delete(_dir, recursive: true);

        private sealed class KeyEchoLocalization : ILocalizationService
        {
            public string GetString(string resourceFile, string key) => key;
            public string GetErrorString(string key) => key;
            public string GetMessageString(string key) => key;
        }
    }
}
