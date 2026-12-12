using System.Globalization;
using Business.Extensions;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Reports;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace Business.Services.Reports
{
    /// <summary>
    /// Пишет отчёт о запуске в .xlsx рядом с сохранённым файлом: листы «Изменения»,
    /// «Внимание» (если есть), «Пропущено» и «Ошибки». Существующие файлы не перезаписываются.
    /// </summary>
    public class RunReportWriter(ILocalizationService localizationService)
    {
        private const string Resource = "RunReport";

        /// <param name="report">Отчёт запуска.</param>
        /// <param name="savedPaths">Куда был сохранён каждый целевой файл.</param>
        /// <returns>Пути созданных отчётов.</returns>
        public List<string> Write(RunReport report, IReadOnlyDictionary<IExcelFile, string> savedPaths)
        {
            List<string> written = [];
            foreach (var (file, savedPath) in savedPaths)
            {
                var changes = report.Changes.Where(c => c.FilePath == file.FileLocation).ToList();
                // Пропущенное в источниках относится ко всем файлам: попадает в каждый отчёт.
                List<SkippedRow> ForFile(IEnumerable<SkippedRow> rows) =>
                    [.. rows.Where(s =>
                        s.FilePath == file.FileLocation || savedPaths.Keys.All(f => f.FileLocation != s.FilePath)
                    )];
                var skipped = ForFile(report.Skipped);
                var warnings = ForFile(report.Warnings);
                if (changes.Count == 0 && skipped.Count == 0 && warnings.Count == 0 && report.Errors.Count == 0)
                    continue;

                var path = GetReportPath(savedPath, report.CreatedAt);
                WriteFile(path, changes, warnings, skipped, report.Errors);
                written.Add(path);
            }
            return written;
        }

        internal static string GetReportPath(string savedPath, DateTime createdAt)
        {
            var directory = Path.GetDirectoryName(savedPath) ?? string.Empty;
            var name = Path.GetFileNameWithoutExtension(savedPath);
            var stamp = createdAt.ToString("yyyy-MM-dd HH-mm-ss");

            var candidate = Path.Combine(directory, $"{name} report {stamp}.xlsx");
            for (var i = 2; File.Exists(candidate); i++)
                candidate = Path.Combine(directory, $"{name} report {stamp} ({i}).xlsx");
            return candidate;
        }

        private void WriteFile(
            string path,
            List<CellChange> changes,
            List<SkippedRow> warnings,
            List<SkippedRow> skipped,
            List<string> errors
        )
        {
            using var package = new ExcelPackage();

            var changesSheet = package.Workbook.Worksheets.Add(L("SheetChanges"));
            WriteTable(
                changesSheet,
                [L("ColSheet"), L("ColRow"), L("ColArticle"), L("ColColumn"), L("ColOld"), L("ColNew"), L("ColPercent")],
                changes.Select(c => new object?[]
                {
                    c.SheetName, c.Row, c.Article, localizationService.GetColumnName(c.Column),
                    AsNumberIfPossible(c.OldValue), AsNumberIfPossible(c.NewValue), c.PercentChange,
                })
            );

            if (warnings.Count > 0)
                WriteRows(package.Workbook.Worksheets.Add(L("TabWarnings")), warnings);
            WriteRows(package.Workbook.Worksheets.Add(L("SheetSkipped")), skipped);

            var errorsSheet = package.Workbook.Worksheets.Add(L("SheetErrors"));
            WriteTable(errorsSheet, [L("ColError")], errors.Select(e => new object?[] { e }));

            package.SaveAs(new FileInfo(path));
        }

        private void WriteRows(ExcelWorksheet sheet, List<SkippedRow> rows) =>
            WriteTable(
                sheet,
                [L("ColSheet"), L("ColRow"), L("ColArticle"), L("ColColumn"), L("ColValue"), L("ColReason"), L("ColFile")],
                rows.Select(s => new object?[]
                {
                    s.SheetName, s.Row, s.Article,
                    s.Column == null ? null : localizationService.GetColumnName(s.Column), s.Value, ReasonText(s.Reason), s.FileName,
                })
            );

        private static void WriteTable(
            ExcelWorksheet sheet,
            string[] headers,
            IEnumerable<object?[]> rows
        )
        {
            for (var c = 0; c < headers.Length; c++)
                sheet.Cells[1, c + 1].Value = headers[c];

            var header = sheet.Cells[1, 1, 1, headers.Length];
            header.Style.Font.Bold = true;
            header.Style.Fill.PatternType = ExcelFillStyle.Solid;
            header.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightGray);

            var r = 2;
            foreach (var row in rows)
            {
                for (var c = 0; c < row.Length; c++)
                    sheet.Cells[r, c + 1].Value = row[c];
                r++;
            }

            sheet.View.FreezePanes(2, 1);
            sheet.Cells[1, 1, Math.Max(r - 1, 1), headers.Length].AutoFilter = true;
            // Не AutoFitColumns: ему нужна libgdiplus, которой на Linux обычно нет, и отчёт не создавался бы.
            for (var c = 1; c <= headers.Length; c++)
            {
                var longest = Enumerable.Range(1, r - 1).Max(i => sheet.Cells[i, c].Text.Length);
                sheet.Column(c).Width = Math.Clamp(longest + 2, 8, 60);
            }
        }

        // Текст вроде «1200 грн» остаётся текстом, как и «1,200»: сколько это, неизвестно (см. ParseNumber).
        private static object? AsNumberIfPossible(string? value) =>
            ExcelRangeExtensions.ParseNumber(value) != null
            && decimal.TryParse(
                value!.Trim().Replace(',', '.'),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var number
            )
                ? number
                : value;

        private string ReasonText(SkipReason reason) =>
            reason switch
            {
                SkipReason.NotFoundInSource => L("ReasonNotFound"),
                SkipReason.NotANumber => L("ReasonNotANumber"),
                SkipReason.EmptyArticle => L("ReasonEmptyArticle"),
                SkipReason.UnknownAvailability => L("ReasonUnknownAvailability"),
                SkipReason.BadSourceNumber => L("ReasonBadSourceNumber"),
                SkipReason.BadSourceDate => L("ReasonBadSourceDate"),
                SkipReason.DuplicateArticle => L("ReasonDuplicateArticle"),
                SkipReason.NoValueInSource => L("ReasonNoValueInSource"),
                SkipReason.ExpiredDiscount => L("ReasonExpiredDiscount"),
                SkipReason.ZeroPrice => L("ReasonZeroPrice"),
                SkipReason.DiscountOver100 => L("ReasonDiscountOver100"),
                SkipReason.OldPriceBelowPrice => L("ReasonOldPriceBelowPrice"),
                SkipReason.DiscountDatesSwapped => L("ReasonDiscountDatesSwapped"),
                SkipReason.SimilarArticle => L("ReasonSimilarArticle"),
                SkipReason.SimilarLink => L("ReasonSimilarLink"),
                SkipReason.LeadingZeros => L("ReasonLeadingZeros"),
                SkipReason.AmbiguousStatus => L("ReasonAmbiguousStatus"),
                SkipReason.TargetDiscountEnded => L("ReasonTargetDiscountEnded"),
                SkipReason.FormulaNotRecalculated => L("ReasonFormulaNotRecalculated"),
                _ => reason.ToString(),
            };

        private string L(string key) => localizationService.GetString(Resource, key);
    }
}
