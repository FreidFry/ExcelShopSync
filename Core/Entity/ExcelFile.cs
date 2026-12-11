using Core.Interfaces.Excel;

namespace Core.Entity
{
    /// <summary>Excel-файл без открытой книги; базовый класс для <c>Business.Models.ExcelFile</c>, который держит книгу.</summary>
    public class ExcelFile(string path) : IExcelFile
    {
        public string FileLocation { get; set; } = path;
        public string FileName { get; set; } = Path.GetFileName(path);
        public string? ShopName { get; set; }
        public IReadOnlyList<string> ShopCandidates { get; set; } = [];
        public string? Language { get; set; }
        public PriceListMatch? PriceList { get; set; }

        public IEnumerable<IExcelSheet> SheetList { get; } = [];
    }
}
