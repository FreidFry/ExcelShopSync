using Core.Enums;

namespace Core.Interfaces.ViewModels
{
    public interface IEditLoadFilesModel
    {
        Task ApplyAsync();
        Task ShowInfoFromPath(string path);
        Task AddFile(FileTagEnum tag);
        Task RemoveFile(FileTagEnum tag);
        Task Cancel();
    }
}
