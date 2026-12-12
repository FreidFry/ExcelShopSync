namespace Core.Operations
{
    /// <summary>
    /// Описание операции: по нему строится список задач в окне и порядок запуска (<see cref="OperationGraph"/>).
    /// Ключи строк — полные, «Файл.Ключ»; сами строки могут лежать в .resx любого модуля.
    /// </summary>
    /// <param name="Id">Постоянное имя: под ним выбор задачи хранится в session.json.</param>
    public sealed record OperationInfo(string Id, string TitleKey)
    {
        /// <summary>
        /// Операции, без которых эта не работает: выполняются раньше. Не зарегистрирована — ошибка при старте,
        /// не выбрана — запуск не начинается.
        /// </summary>
        public IReadOnlyList<string> DependsOn { get; init; } = [];

        /// <summary>Операции, после которых выполняется эта. Тех, которых нет, порядок не касается.</summary>
        public IReadOnlyList<string> RunAfter { get; init; } = [];

        /// <summary>Операции, до которых выполняется эта. Тех, которых нет, порядок не касается.</summary>
        public IReadOnlyList<string> RunBefore { get; init; } = [];

        /// <summary>
        /// Операции, которые делают работу этой: если хоть одна из них запускается, эта пропускается.
        /// Порядок не задаёт; те, которых нет, не учитываются.
        /// </summary>
        public IReadOnlyList<string> SkipWhen { get; init; } = [];

        public string? DescriptionKey { get; init; }

        /// <summary>Заголовок группы в списке задач. У подпункта не нужен.</summary>
        public string? GroupKey { get; init; }

        /// <summary>
        /// Основные задачи, если операция — их подпункт: выполняется, только пока включена хотя бы одна из них.
        /// У нескольких основных задач это один общий флажок.
        /// </summary>
        public IReadOnlyList<string> ParentIds { get; init; } = [];

        /// <summary>Название в роли подпункта, если оно отличается от обычного.</summary>
        public string? SubTitleKey { get; init; }

        /// <summary>Что показать в сводке основной задачи, когда подпункт включён.</summary>
        public string? SummaryKey { get; init; }

        /// <summary>Параметры-флажки операции. Один параметр может быть у нескольких операций.</summary>
        public IReadOnlyList<OperationOption> Options { get; init; } = [];

        /// <summary>Нужны ли задаче источники.</summary>
        public bool NeedsSource { get; init; } = true;

        /// <summary>
        /// Колонки (<see cref="Consts.ConstColumn"/>), значения которых задача берёт из источников:
        /// остальные из файлов не читаются.
        /// </summary>
        public IReadOnlyList<string> SourceColumns { get; init; } = [];

        /// <summary>
        /// Колонки целевого файла, из которых, кроме артикула, нужна хотя бы одна (пусто — достаточно артикула):
        /// иначе пользователь увидит, чего не хватило. <c>null</c> — не проверять.
        /// </summary>
        public IReadOnlyList<string>? Columns { get; init; }
    }
}
