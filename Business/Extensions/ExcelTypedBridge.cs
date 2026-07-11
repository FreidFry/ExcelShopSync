using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Extensions
{
    /// <summary>
    /// Единственная точка связи между нетипизированными интерфейсами Core и EPPlus-реализацией.
    /// </summary>
    internal static class ExcelTypedBridge
    {
        internal static ExcelWorksheet AsWorksheet(IExcelSheet sheet) =>
            ((IExcelSheet<ExcelWorksheet>)sheet).Worksheet;

        internal static ExcelPackage AsPackage(IExcelFile file) =>
            ((IExcelFile<ExcelPackage, ExcelWorksheet>)file).ExcelPackage;
    }
}
