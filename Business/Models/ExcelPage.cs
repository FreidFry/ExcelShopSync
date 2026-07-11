using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Models
{
    public class ExcelPage : IExcelSheet<ExcelWorksheet>
    {

        public string SheetName { get; set; }
        public ExcelWorksheet Worksheet { get; set; }
        public Dictionary<string, int>? UnmappedHeaders { get; set; }
        public Dictionary<string, int>? MappedHeaders { get; set; }

        public ExcelPage(ExcelWorksheet worksheet)
        {
            SheetName = worksheet.Name;
            Worksheet = worksheet;
        }
    }
}
