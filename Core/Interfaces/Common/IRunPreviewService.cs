using Core.Reports;

namespace Core.Interfaces.Common
{
    /// <summary>Показывает изменения запуска до сохранения файлов.</summary>
    public interface IRunPreviewService
    {
        /// <returns><c>true</c>, если пользователь разрешил сохранить файлы.</returns>
        Task<bool> ConfirmSaveAsync(RunReport report);
    }
}
