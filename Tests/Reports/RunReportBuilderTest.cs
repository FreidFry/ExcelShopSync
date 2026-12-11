using Business.Extensions;
using Business.Services.Reports;
using Business.Services.Storage;
using Core.Entity;
using Core.Interfaces.DataBase;
using Core.Interfaces.Excel;
using Core.Properties;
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

        private RunReportBuilder Builder() => new(_files, _products, new IdentitySearcher(), null!, new ProductProcessingOptions(), new LocalizationService());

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
            var builder = Builder();
            var before = builder.Capture();

            _sheet.Cells[2, 2].Value = null;
            _sheet.Cells[3, 2].Value = 5m;
            _sheet.Cells[4, 2].Value = 7m;
            var report = builder.Build(before, checkSource: false, []);

            Assert.Equal(
                [(2, "100", null), (3, null, "5"), (4, null, "7"), (5, null, "7")],
                report.Changes.Select(c => (c.Row, c.OldValue, c.NewValue))
            );
        }

        // Столбец, оформленный до конца листа, занимал в снимке сотни мегабайт.
        [Fact]
        public void Capture_StyledEmptyRows_TakeNoMemory()
        {
            _sheet.Cells[1048576, 1].Style.Font.Bold = true;
            var builder = Builder();
            var memory = GC.GetTotalMemory(forceFullCollection: true);

            var before = builder.Capture();

            Assert.InRange(GC.GetTotalMemory(forceFullCollection: true) - memory, long.MinValue, 20_000_000);
            GC.KeepAlive(before);
        }

        [Fact]
        public void Build_ChangedCell_ReportsOldNewAndPercent()
        {
            var builder = Builder();
            var before = builder.Capture();

            _sheet.Cells[2, 2].Value = 150m;
            var report = builder.Build(before, checkSource: false, []);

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
            var builder = Builder();
            var report = builder.Build(builder.Capture(), checkSource: false, ["err"]);

            Assert.Empty(report.Changes);
            Assert.Equal(["err"], report.Errors);
        }

        [Fact]
        public void Build_TextInPriceColumn_ReportedAsNotANumber()
        {
            _sheet.Cells[3, 2].Value = "по запросу";
            var builder = Builder();

            var report = builder.Build(builder.Capture(), checkSource: false, []);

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
            var builder = Builder();

            var report = builder.Build(builder.Capture(), checkSource: true, []);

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
            var builder = Builder();

            var report = builder.Build(builder.Capture(), checkSource: true, []);

            var skipped = Assert.Single(report.Skipped);
            Assert.Equal(SkipReason.EmptyArticle, skipped.Reason);
            Assert.Equal(4, skipped.Row);
        }

        [Fact]
        public void Build_CheckSourceWithoutSourceFiles_SkipsMissingCheck()
        {
            var builder = Builder();
            var report = builder.Build(builder.Capture(), checkSource: true, []);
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
            var builder = Builder();
            var before = builder.Capture();

            _sheet.Cells[2, 2].Value = 1500m;
            var report = builder.Build(before, checkSource: false, []);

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

            public void Load() { }
        }
    }
}
