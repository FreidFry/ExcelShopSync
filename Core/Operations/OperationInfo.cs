namespace Core.Operations
{
    /// <summary>Этап запуска. Операции выполняются по этапам, а внутри этапа — в порядке регистрации.</summary>
    public enum RunPhase
    {
        /// <summary>Перенос данных из источников.</summary>
        Transfer,

        /// <summary>Правка уже перенесённых данных: наценка должна считаться от новой цены.</summary>
        Adjust,

        /// <summary>Проверка результата.</summary>
        Check,
    }

    /// <summary>
    /// Описание операции: по нему строится список задач в окне и порядок запуска.
    /// Ключи строк — полные, «Файл.Ключ»; сами строки могут лежать в .resx любого модуля.
    /// </summary>
    /// <param name="Id">Постоянное имя: под ним выбор задачи хранится в session.json.</param>
    public sealed record OperationInfo(string Id, RunPhase Phase, string TitleKey)
    {
        public string? DescriptionKey { get; init; }

        /// <summary>Заголовок группы в списке задач. У подпункта не нужен.</summary>
        public string? GroupKey { get; init; }

        /// <summary>
        /// Основная задача, если операция — её подпункт: выполняется, только пока основная включена.
        /// </summary>
        public string? ParentId { get; init; }

        /// <summary>Название в роли подпункта, если оно отличается от обычного.</summary>
        public string? SubTitleKey { get; init; }

        /// <summary>Что показать в сводке основной задачи, когда подпункт включён.</summary>
        public string? SummaryKey { get; init; }

        /// <summary>Параметры-флажки операции. Один параметр может быть у нескольких операций.</summary>
        public IReadOnlyList<OperationOption> Options { get; init; } = [];
    }

    /// <summary>Параметр операции: сам ничего не выполняет, только меняет её поведение.</summary>
    public sealed record OperationOption(
        string Id,
        string TitleKey,
        string? DescriptionKey = null,
        string? SummaryKey = null
    );
}
