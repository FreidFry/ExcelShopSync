namespace Core.Interfaces.Operations
{
    public interface IOperationTaskFactory
    {
        Task ExecuteOperations(IReadOnlyList<string> tasks);

        /// <summary>
        /// Запуск с ходом выполнения и возможностью остановки. Остановить можно до сохранения;
        /// тогда файлы не сохраняются.
        /// </summary>
        Task ExecuteOperations(
            IReadOnlyList<string> tasks,
            IProgress<RunProgress>? progress,
            CancellationToken cancellationToken
        );
    }
}
