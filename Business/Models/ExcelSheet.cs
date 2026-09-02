using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Models
{
    public class ExcelSheet : Core.Entity.ExcelSheet, IExcelSheet<ExcelWorksheet>
    {
        public ExcelWorksheet Worksheet { get; set; }

        public ExcelSheet(ExcelWorksheet worksheet)
        {
            SheetName = worksheet.Name;
            Worksheet = worksheet;
        }
    }
}
