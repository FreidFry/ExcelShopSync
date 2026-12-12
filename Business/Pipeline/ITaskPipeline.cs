using Core.Interfaces.Operations;
using Core.Operations;
using Core.Reports;

namespace Business.Pipeline
{
    /// <summary>
    /// Обработка файлов: подготовка и один проход по строкам, на котором работают сразу все задачи.
    /// На диск не пишет ничего — сохраняет <c>OperationTaskFactory</c> после согласия пользователя.
    /// </summary>
    public interface ITaskPipeline
    {
        /// <summary>Задачи запуска в порядке выполнения. Заполняется в <see cref="Prepare"/>.</summary>
        IReadOnlyList<ISyncOperation> Operations { get; }

        /// <summary>Создаёт задачи и читает для них товары из источников.</summary>
        void Prepare(IReadOnlyList<OperationInfo> operations);

        /// <summary>Проходит по открытым файлам и собирает отчёт об изменениях.</summary>
        /// <param name="errors">Сюда добавляются ошибки задач и отчёта.</param>
        RunReport Process(HashSet<string> errors, Action<RunProgress> onProgress);
    }
}
