using Core.Reports;

namespace Business.Pipeline
{
    /// <summary>
    /// Задача, выбираемая галочкой в окне. По файлам сама не ходит: строки ей подаёт <see cref="TaskPipeline"/>.
    /// Регистрируется вместе с описанием <see cref="Core.Operations.OperationInfo"/>, создаётся заново на каждый запуск.
    /// Обязателен только <see cref="OpenSheet"/> — остальное нужно отдельным задачам.
    /// </summary>
    public interface ISyncOperation
    {
        /// <summary>Локализованные ошибки для пользователя.</summary>
        List<string> Errors { get; }

        /// <summary>
        /// Что делать со строками листа; <c>null</c> — на этом листе нечего. Листы без колонки артикула сюда не попадают.
        /// Исключение снимает задачу с листа: остальным задачам и листам оно не мешает.
        /// </summary>
        Action<RowContext>? OpenSheet(SheetContext sheet);

        /// <summary>Проверка перед проходом. <c>false</c> — в этом запуске задача не выполняется.</summary>
        bool Start() => true;

        /// <summary>Задача сама сообщает об источниках, из которых ничего не прочитано.</summary>
        bool ReportsEmptySources => false;

        /// <summary>Вопрос пользователю после прохода, до предпросмотра: при отказе ничего не сохраняется.</summary>
        (string Title, string Text)? GetQuestion() => null;

        /// <summary>Правка файлов после согласия в предпросмотре.</summary>
        /// <returns>Пути файлов, которые из-за неё надо сохранить, даже если значения в них прежние.</returns>
        IEnumerable<string> BeforeSave(RunReport report) => [];
    }
}
