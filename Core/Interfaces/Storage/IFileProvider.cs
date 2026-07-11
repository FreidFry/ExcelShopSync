using Core.Interfaces.Excel;

namespace Core.Interfaces.Storage
{
    public interface IFileProvider
    {
        IExcelFile FetchExcelFile(string path);
        List<IExcelFile> FetchExcelFile(List<string> paths);
        Task<List<string>?> PickExcelFilePaths();
    }
}
