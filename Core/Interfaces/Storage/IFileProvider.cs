using Core.Interfaces.Excel;

namespace Core.Interfaces.Storage
{
    public interface IFileProvider
    {
        IExcelFile FetchExcelFile(string path);
        List<IExcelFile> FetchExcelFile(List<string> paths);
        Task<List<string>?> PickExcelFilePaths();

        /// <returns>Путь к файлу базы или <c>null</c>, если пользователь отказался.</returns>
        Task<string?> PickDatabaseFilePath();
    }
}
