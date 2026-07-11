using Business.Extensions;
using Business.Models;
using Core.Interfaces.Excel;
using Core.Interfaces.Storage;
using OfficeOpenXml;

namespace Business.Factories
{
    public class ExcelPageFactory(IColumnMappingStorage columnMappingStorage) : IExcelPageFactory<ExcelWorksheet>
    {
        public IExcelSheet<ExcelWorksheet> BuildPage(ExcelWorksheet worksheet)
        {
            var page = new ExcelPage(worksheet)
            {
                UnmappedHeaders = GetRawHeaders(worksheet)
            };
            page.MappedHeaders = GetHeaders(page.UnmappedHeaders);

            return page;
        }

        private static Dictionary<string, int>? GetRawHeaders(ExcelWorksheet? worksheet)
        {
            if (worksheet?.Dimension == null)
                return [];

            return worksheet.GetRowValueColumnMap(worksheet.Dimension.Start.Row);
        }

        private Dictionary<string, int> GetHeaders(Dictionary<string, int>? undefinedHeaders)
        {
            var template = columnMappingStorage.Columns;

            return undefinedHeaders == null ? [] : template
            .SelectMany(pair => pair.Value, (pair, name) => new { pair.Key, Name = name })
            .Where(x => undefinedHeaders.ContainsKey(x.Name))
            .GroupBy(x => x.Key)
            .ToDictionary(
                g => g.Key,
                g => undefinedHeaders[g.First().Name]
            );
        }
    }
}
