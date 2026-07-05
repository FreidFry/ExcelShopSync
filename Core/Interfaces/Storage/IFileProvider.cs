using Core.Interfaces.Excel;

namespace Core.Interfaces.Storage
{
    /// <summary>
    /// Describes operations for locating, loading, and selecting Excel files for processing.
    /// </summary>
    public interface IFileProvider
    {
        IExcelFile FetchExcelFile(string path);
        List<IExcelFile> FetchExcelFile(List<string> paths);
        Task<List<string>?> PickExcelFilePaths();
    }
}
