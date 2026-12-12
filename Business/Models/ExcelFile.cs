using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Models
{
    /// <summary>Файл вместе с открытой книгой EPPlus. Книга держит файл открытым — освобождать через <see cref="Dispose"/>.</summary>
    public class ExcelFile(string path) : Core.Entity.ExcelFile(path), IExcelFile<ExcelPackage, ExcelWorksheet>, IDisposable
    {
        public ExcelPackage ExcelPackage { get; set; } = new ExcelPackage(new FileInfo(path));
        public new List<IExcelSheet<ExcelWorksheet>> SheetList { get; set; } = [];

        // Без явной реализации IExcelFile.SheetList отдавал пустой список базового класса,
        // и операции, работающие через IExcelFile, не видели ни одного листа.
        IEnumerable<IExcelSheet> IExcelFile.SheetList => SheetList;

        public void Dispose()
        {
            ExcelPackage.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
