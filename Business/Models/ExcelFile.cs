using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Models
{
    public class ExcelFile(string path) : Core.Entity.ExcelFile(path), IExcelFile<ExcelPackage, ExcelWorksheet>
    {
        public ExcelPackage ExcelPackage { get; set; } = new ExcelPackage(new FileInfo(path));
        public new List<IExcelSheet<ExcelWorksheet>> SheetList { get; set; } = [];
    }
}
