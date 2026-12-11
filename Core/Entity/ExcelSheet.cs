using Core.Interfaces.Excel;
using Core.Objects;

namespace Core.Entity
{
    public class ExcelSheet : IExcelSheet
    {
        public string SheetName { get; set; } = string.Empty;
        public Dictionary<string, int>? UnmappedHeaders { get; set; }
        public Dictionary<string, int>? MappedHeaders { get; set; }
        public HashSet<Cell> BlockedCells { get; } = [];
        public Dictionary<int, decimal> ExactPrices { get; } = [];
    }
}
