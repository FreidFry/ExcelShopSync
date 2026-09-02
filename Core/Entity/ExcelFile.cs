using Core.Interfaces.Excel;

namespace Core.Entity
{
    public class ExcelFile(string path) : IExcelFile
    {
        public string FileLocation { get; set; } = path;
        public string FileName { get; set; } = Path.GetFileName(path);
        public string? ShopName { get; set; }
        public string? Language { get; set; }

        public IEnumerable<IExcelSheet> SheetList { get; } = [];
    }
}
