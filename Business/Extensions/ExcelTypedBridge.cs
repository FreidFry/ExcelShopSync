using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Extensions
{
    /// <summary>
    /// Переход от библиотеко-независимых интерфейсов Core к объектам EPPlus.
    /// Приведение безопасно: все файлы и листы создаются фабриками Business.
    /// </summary>
    internal static class ExcelTypedBridge
    {
        internal static ExcelWorksheet AsWorksheet(this IExcelSheet sheet) =>
            ((IExcelSheet<ExcelWorksheet>)sheet).Worksheet;

        internal static List<IExcelSheet<ExcelWorksheet>> AsWorksheet(this ICollection<IExcelSheet> sheets) =>
            [.. sheets.Cast<IExcelSheet<ExcelWorksheet>>()];

        internal static ExcelPackage AsPackage(this IExcelFile file) =>
            ((IExcelFile<ExcelPackage, ExcelWorksheet>)file).ExcelPackage;

        internal static IExcelSheet AsBaseWorkSheet(this IExcelSheet<ExcelWorksheet> sheet) => sheet;

        internal static List<IExcelSheet> AsBaseWorksheet(this ICollection<IExcelSheet<ExcelWorksheet>> sheets) => [.. sheets.Cast<IExcelSheet>()];
    }
}
