namespace Core.Interfaces.ViewModels
{
    public interface IMainViewModel
    {
        string IncreasePercentTextBox { get; set; }

        Task CheckForUpdates();
        Task ExecuteTasks();

        /// <summary>Восстанавливает прошлый выбор задач, процента и файлов.</summary>
        /// <returns>Имена отмеченных задач (Tag строк в окне).</returns>
        IReadOnlyCollection<string> RestoreSession();

        /// <summary>Запоминает текущий выбор до следующего запуска.</summary>
        void SaveSession();

        /// <summary>Останавливает текущий запуск, если он идёт (до сохранения файлов).</summary>
        void StopRun();
    }
}
