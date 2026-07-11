using Core.Interfaces.Excel;

namespace Business.Services.Excel
{
    public interface IExcelPageService
    {
        string[] GetWorksheetHeaders(IExcelSheet sheet);
    }
}
