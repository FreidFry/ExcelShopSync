using Core.Interfaces.Excel;
using OfficeOpenXml;

namespace Business.Extensions
{
    public static class ExcelFileExtensions
    {
        public static ExcelPackage GetPackage(this IExcelFile file) =>
            ExcelTypedBridge.AsPackage(file);

        public static void SavePackage(this IExcelFile file) => file.GetPackage().Save();

        public static void SavePackageAs(this IExcelFile file, string path) =>
            file.GetPackage().SaveAs(new FileInfo(path));
    }
}
