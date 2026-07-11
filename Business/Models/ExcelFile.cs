using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Models
{
    public class ExcelFile(string path) : IExcelFile<ExcelPackage, ExcelWorksheet>
    {
        public string FileLocation { get; set; } = path;
        public string FileName { get; set; } = Path.GetFileName(path);
        public string? ShopName { get; set; }
        public string? Language { get; set; }

        public ExcelPackage ExcelPackage { get; set; } = new ExcelPackage(new FileInfo(path));
        public List<IExcelSheet<ExcelWorksheet>> SheetList { get; set; } = [];
        IEnumerable<IExcelSheet> IExcelFile.SheetList => SheetList;
    }
}
