using Avalonia;

namespace Core.Interfaces.Operations
{
    public interface IOperationTaskFactory
    {
        IExecuteOperation? CreateTask(string taskName);

        Task ExecuteOperations(Visual parent);
        Task ExecuteOperations(List<string> tasks);

        /// <summary>
        /// Запуск с ходом выполнения и возможностью остановки. Остановить можно до сохранения;
        /// тогда файлы не сохраняются.
        /// </summary>
        Task ExecuteOperations(
            List<string> tasks,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        );

        bool HasCheckedCheckbox(Visual parent);
        bool HasCheckedCheckbox(int count);
    }
}
