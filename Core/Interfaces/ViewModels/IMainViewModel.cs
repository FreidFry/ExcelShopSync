namespace Core.Interfaces.ViewModels
{
    public interface IMainViewModel
    {
        Task CheckForUpdates();
        Task ExecuteTasks();

        /// <summary>Восстанавливает прошлый выбор задач, процента и файлов.</summary>
        void RestoreSession();

        /// <summary>Запоминает текущий выбор до следующего запуска.</summary>
        void SaveSession();

        /// <summary>Останавливает текущий запуск, если он идёт (до сохранения файлов).</summary>
        void StopRun();
    }
}
