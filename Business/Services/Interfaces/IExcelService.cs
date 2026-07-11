using Core.Interfaces.Excel;

namespace Business.Services.Interfaces
{
    public interface IExcelService
    {
        Task ShowFileDetails(IExcelFile file);
        string ShowPageDetails(IExcelSheet sheet);
    }
}
