using Business.Extensions;
using Business.Pipeline;
using Business.Services.Reports;
using Business.Services.Storage;
using Core.Entity;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Operations;
using Core.Reports;
using Localization;
using OfficeOpenXml;

namespace Tests.Reports
{
    public class RunReportBuilderTest : IDisposable
    {
        private readonly FileStorage _files = new();
        private readonly ProductStorage _products = new();
        private readonly Business.Models.ExcelFile _target;
        private readonly ExcelWorksheet _sheet;

        public RunReportBuilderTest()
        {
            _target = new Business.Models.ExcelFile(Path.Combine(Path.GetTempPath(), "report-test.xlsx"))
            {
                ShopName = "SHOP",
            };
            _sheet = _target.ExcelPackage.Workbook.Worksheets.Add("Sheet1");
            _sheet.Cells[1, 1].Value = "Article";
            _sheet.Cells[1, 2].Value = "Price";
            _sheet.Cells[2, 1].Value = "A1";
            _sheet.Cells[2, 2].Value = 100m;
            _sheet.Cells[3, 1].Value = "A2";
            _sheet.Cells[3, 2].Value = 200m;

            _target.SheetList =
            [
                new Business.Models.ExcelSheet(_sheet)
                {
                    MappedHeaders = new() { ["Article"] = 1, ["Price"] = 2 },
                },
            ];
            _files.AddTarget([_target]);
        }

        private RunReportBuilder Builder() => new(_files, _products, null!, new LocalizationService());

        private SheetContext Sheet() =>
            new(_target, _target.SheetList[0], _products, new IdentitySearcher(), null!, new RunTimings());

        /// <summary>Отчёт о запуске, в котором единственная задача делает <paramref name="change"/>.</summary>
        private RunReport Run(Action? change = null, bool needsSource = false, params string[] errors)
        {
            var builder = Builder();
            var sheet = Sheet();
            var rows = sheet.GetRowGroups().SelectMany(g => g).ToList();

            builder.Begin([new OperationInfo("Test", "F.Test") { NeedsSource = needsSource }]);
            builder.OpenSheet(sheet);
            builder.BeforeRows(rows);
            change?.Invoke();
            builder.AfterRows(rows);
            builder.CloseSheet();
            return builder.Build(errors);
        }

        [Fact]
        public void SheetList_ThroughInterface_ReturnsTypedSheets()
        {
            IExcelFile file = _target;
            Assert.Single(file.SheetList);
        }

        // Пустых ячеек в снимке нет: изменения в них всё равно должны быть видны, в том числе у объединённых.
        [Fact]
        public void Build_EmptyCells_ChangesAreReported()
        {
            _sheet.Cells[3, 2].Value = null;
            _sheet.Cells[4, 1].Value = "A3";
            _sheet.Cells[5, 1].Value = "A4";
            _sheet.Cells[4, 2, 5, 2].Merge = true;
            var report = Run(() =>
            {
                _sheet.Cells[2, 2].Value = null;
                _sheet.Cells[3, 2].Value = 5m;
                _sheet.Cells[4, 2].Value = 7m;
            });

            Assert.Equal(
                [(2, "100", null), (3, null, "5"), (4, null, "7"), (5, null, "7")],
                report.Changes.Select(c => (c.Row, c.OldValue, c.NewValue))
            );
        }

        // Столбец, оформленный до конца листа, занимал в снимке сотни мегабайт.
        [Fact]
        public void Pass_StyledEmptyRows_TakeNoMemory()
        {
            _sheet.Cells[1048576, 1].Style.Font.Bold = true;
            var builder = Builder();
            var sheet = Sheet();
            var memory = GC.GetTotalMemory(forceFullCollection: true);

            builder.Begin([]);
            builder.OpenSheet(sheet);
            foreach (var rows in sheet.GetRowGroups())
            {
                builder.BeforeRows(rows);
                builder.AfterRows(rows);
            }

            Assert.InRange(GC.GetTotalMemory(forceFullCollection: true) - memory, long.MinValue, 20_000_000);
            GC.KeepAlive(builder);
        }

        // Общая ячейка связывает строки: задачи должны обработать их вместе. Лист без объединений идёт построчно.
        [Fact]
        public void RowGroups_JoinRowsWithCommonCell()
        {
            foreach (var row in Enumerable.Range(4, 5))
                _sheet.Cells[row, 1].Value = $"A{row}";
            _sheet.Cells[1, 4, 2, 4].Merge = true; // начинается в шапке
            _sheet.Cells[4, 2, 5, 2].Merge = true;
            _sheet.Cells[5, 3, 6, 3].Merge = true;
            _sheet.Cells[7, 1, 7, 3].Merge = true; // в одной строке

            Assert.Equal(
                ["2", "3", "4,5,6", "7", "8"],
                Sheet().GetRowGroups().Select(g => string.Join(",", g.Select(r => r.Number)))
            );
        }

        [Fact]
        public void Build_ChangedCell_ReportsOldNewAndPercent()
        {
            var report = Run(() => _sheet.Cells[2, 2].Value = 150m);

            var change = Assert.Single(report.Changes);
            Assert.Equal("A1", change.Article);
            Assert.Equal("Price", change.Column);
            Assert.Equal(2, change.Row);
            Assert.Equal("100", change.OldValue);
            Assert.Equal("150", change.NewValue);
            Assert.Equal(50m, change.PercentChange);
        }

        [Fact]
        public void Build_NothingChanged_NoChanges()
        {
            var report = Run(errors: "err");

            Assert.Empty(report.Changes);
            Assert.Equal(["err"], report.Errors);
        }

        [Fact]
        public void Build_TextInPriceColumn_ReportedAsNotANumber()
        {
            _sheet.Cells[3, 2].Value = "по запросу";

            var report = Run();

            var skipped = Assert.Single(report.Skipped);
            Assert.Equal(SkipReason.NotANumber, skipped.Reason);
            Assert.Equal("A2", skipped.Article);
            Assert.Equal("Price", skipped.Column);
        }

        [Fact]
        public void Build_CheckSource_ReportsArticlesMissingFromSource()
        {
            _files.AddSource([new Core.Entity.ExcelFile("source.xlsx")]);
            _products.AddProduct(new Product { Article = "A1", Price = 1 });

            var report = Run(needsSource: true);

            var skipped = Assert.Single(report.Skipped);
            Assert.Equal(SkipReason.NotFoundInSource, skipped.Reason);
            Assert.Equal("A2", skipped.Article);
        }

        [Fact]
        public void Build_RowWithDataButNoArticle_ReportedAsEmptyArticle()
        {
            _sheet.Cells[4, 2].Value = 70m; // строка 4: цена есть, артикула нет
            _files.AddSource([new Core.Entity.ExcelFile("source.xlsx")]);
            _products.AddProduct(new Product { Article = "A1" });
            _products.AddProduct(new Product { Article = "A2" });

            var report = Run(needsSource: true);

            var skipped = Assert.Single(report.Skipped);
            Assert.Equal(SkipReason.EmptyArticle, skipped.Reason);
            Assert.Equal(4, skipped.Row);
        }

        [Fact]
        public void Build_CheckSourceWithoutSourceFiles_SkipsMissingCheck()
        {
            var report = Run(needsSource: true);
            Assert.Empty(report.Skipped);
        }

        [Theory]
        [InlineData(100, 150, 50)]
        [InlineData(200, 100, -50)]
        [InlineData(3, 4, 33.3)]
        public void PercentChange_Numbers(int oldValue, int newValue, decimal expected) =>
            Assert.Equal(expected, RunReportBuilder.PercentChange(oldValue, newValue));

        [Theory]
        [InlineData(0, 10)]
        [InlineData(null, 10)]
        [InlineData(10, null)]
        public void PercentChange_NotComputable_ReturnsNull(int? oldValue, int? newValue) =>
            Assert.Null(RunReportBuilder.PercentChange(oldValue, newValue));

        // Процент считается по тем же правилам, что и перенос: «1,200» — неизвестно сколько, а не 1.2.
        [Theory]
        [InlineData("1 200", 25)]
        [InlineData("1200 грн", 25)]
        [InlineData("1,200", null)]
        public void Build_TextPrice_PercentFollowsTransferRules(string oldPrice, int? percent)
        {
            _sheet.Cells[2, 2].Value = oldPrice;
            var report = Run(() => _sheet.Cells[2, 2].Value = 1500m);

            Assert.Equal(percent, Assert.Single(report.Changes).PercentChange);
        }

        [Fact]
        public void GetArticle_Number_DoesNotDependOnCulture()
        {
            _sheet.Cells[2, 1].Value = 10.5;
            var culture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
                Assert.Equal("10.5", _sheet.GetArticle(2, 1));
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = culture;
            }
        }

        [Fact]
        public void GetDecimalWithString_Text_ReturnsNullInsteadOfZero() =>
            Assert.Null(ExcelRangeExtensions.GetDecimalWithString("abc", false));

        public void Dispose() => _target.Dispose();

        private sealed class IdentitySearcher : IDatabaseSearcher
        {
            public string SearchProduct(string shopName, string productName) => productName;

            public IEnumerable<string> GetLinkedArticles(string shopName) => [];

            public void Load() { }
        }
    }
}
