using Core.Consts;
using Core.Entity;
using Core.Interfaces.Common;
using Core.Interfaces.Excel;
using Core.Interfaces.Shop;
using Core.Interfaces.Storage;
using Localization;
using Microsoft.Extensions.DependencyInjection;
using OfficeOpenXml;
using Tests.Settings;
using global::Ui.ModelView.View;

namespace Tests.Ui
{
    public class FileDetailsTest : IDisposable
    {
        private readonly TempAppPaths _paths = new();
        private readonly ServiceProvider _provider;

        public FileDetailsTest()
        {
            var services = new ServiceCollection();
            services.AddDependencyInjection();
            services.AddSingleton<IAppPathsProvider>(_paths);
            services.AddSingleton<ILogger>(new NullLogger());
            _provider = services.BuildServiceProvider();

            var shop = new ShopTemplate { Name = "SHOP", Article = "Код", Price = "Ціна", UnmappedHeaders = ["Код", "Ціна", "Колір"] };
            _provider.GetRequiredService<IShopStorage>().AddShop(shop);
            _provider.GetRequiredService<IColumnMappingStorage>().AddColumn(shop);
        }

        private FileDetails Read(Action<ExcelWorksheet> fill)
        {
            var path = Path.Combine(_paths.AppStorageRootPath, "file.xlsx");
            using (var package = new ExcelPackage(new FileInfo(path)))
            {
                fill(package.Workbook.Worksheets.Add("Лист"));
                package.Save();
            }
            var details = _provider.GetRequiredService<IFileDetailsReader>().Read(path);
            // Книга закрыта: файл можно удалить.
            File.Delete(path);
            return details;
        }

        private static void Write(ExcelWorksheet sheet, params object?[][] rows)
        {
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < rows[r].Length; c++)
                    sheet.Cells[r + 1, c + 1].Value = rows[r][c];
        }

        [Fact]
        public void ShopFile_ColumnsAndDataAreRecognized()
        {
            var details = Read(s => Write(s, ["Код", "Колір", "Ціна"], ["A1", "red", 10], ["A2", null, 20]));

            var sheet = Assert.Single(details.Sheets);
            Assert.Equal(("SHOP", 1, 2), (details.ShopName, sheet.HeaderRow, sheet.RowCount));
            Assert.Equal([ConstColumn.Article, null, ConstColumn.Price], sheet.Columns.Select(c => c.LogicalColumn));
            Assert.Equal(["A", "B", "C"], sheet.Columns.Select(c => c.Letter));
            Assert.Equal(["A2", "", "20"], sheet.Preview[1]);
        }

        [Fact]
        public void PriceList_HeadersAreFoundBelowTitle()
        {
            var details = Read(s => Write(s, ["Прайс фирмы"], [null], [null, "Артикул", "Цена"], [null, "A1", 5]));

            var sheet = Assert.Single(details.Sheets);
            Assert.Null(details.ShopName);
            Assert.Equal((3, 1), (sheet.HeaderRow, sheet.RowCount));
            Assert.Equal([ConstColumn.Article, ConstColumn.Price], sheet.Columns.Select(c => c.LogicalColumn));
        }

        [Fact]
        public void EmptySheet_IsDescribed()
        {
            var details = Read(_ => { });
            Assert.Empty(Assert.Single(details.Sheets).Columns);

            var view = Assert.Single(ViewModel(details).Sheets);
            Assert.True(view is { IsEmpty: true, IsArticleMissing: true });
        }

        [Fact]
        public void ViewModel_SplitsUsedAndOtherColumns()
        {
            var vm = ViewModel(Read(s => Write(s, ["Код", "Колір", "Ціна"], [null, "red", 10], ["A2", "", 20])));

            var sheet = vm.SelectedSheet!;
            Assert.True(vm.HasShop);
            Assert.False(sheet.IsArticleMissing);
            Assert.Equal(["Колір"], sheet.Others);
            // Пример — первое непустое значение.
            Assert.Equal(("Код", "A", "A2"), (sheet.Recognized[0].Header, sheet.Recognized[0].Letter, sheet.Recognized[0].Sample));
            Assert.Equal(2, sheet.Recognized.Count(c => c.IsFound));
        }

        private static FileDetailsViewModel ViewModel(FileDetails details) =>
            new(details, new LocalizationService(), _ => Task.FromResult<FileDetails?>(null));

        public void Dispose()
        {
            _provider.Dispose();
            _paths.Dispose();
        }
    }
}
