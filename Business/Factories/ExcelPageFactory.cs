using Business.Extensions;
using Business.Models;
using Core.Interfaces.Excel;
using OfficeOpenXml;
using ShopTemplate = Core.Entity.ShopTemplate;

namespace Business.Factories
{
    /// <summary>
    /// Описание листа: заголовки первой строки как есть (по ним узнаётся магазин)
    /// и их сопоставление логическим колонкам (по ним работают операции) — когда магазин уже узнан.
    /// </summary>
    public class ExcelPageFactory : IExcelPageFactory<ExcelWorksheet>
    {
        public IExcelSheet<ExcelWorksheet> BuildPage(ExcelWorksheet worksheet) =>
            new ExcelSheet(worksheet) { UnmappedHeaders = GetRawHeaders(worksheet), MappedHeaders = [] };

        // Только шаблон своего магазина: другой магазин мог назвать тем же заголовком другую колонку.
        public void MapHeaders(IExcelSheet page, ShopTemplate shop)
        {
            var headers = page.UnmappedHeaders ?? [];
            page.MappedHeaders = shop
                .GetColumns()
                .Where(column => headers.ContainsKey(column.Value))
                .ToDictionary(column => column.Key, column => headers[column.Value]);
        }

        private static Dictionary<string, int>? GetRawHeaders(ExcelWorksheet? worksheet)
        {
            if (worksheet?.Dimension == null)
                return [];

            return worksheet.GetRowValueColumnMap(worksheet.Dimension.Start.Row);
        }
    }
}
