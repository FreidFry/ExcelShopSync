namespace Business.Pipeline
{
    /// <summary>Вопрос с вариантами ответа.</summary>
    /// <param name="Options">
    /// Варианты: что получит задача и что увидит пользователь. Для «Применить ко всем» значение должно быть правилом
    /// («меньшая цена»), а не самой ценой: оно подставится и в следующие вопросы.
    /// </param>
    public record RunQuestion<T>(string Title, string Text, IReadOnlyList<(T Value, string Text)> Options)
        where T : notnull
    {
        /// <summary>
        /// Общее имя однотипных вопросов. Если задано, в окне есть «Применить ко всем»: после него вопросы с тем же
        /// именем до конца запуска не показываются.
        /// </summary>
        public string? RepeatKey { get; init; }
    }
}
