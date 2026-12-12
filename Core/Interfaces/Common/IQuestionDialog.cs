namespace Core.Interfaces.Common
{
    /// <summary>Окно вопроса во время запуска. Вызывается из фонового потока.</summary>
    public interface IQuestionDialog
    {
        /// <param name="options">Варианты ответа; пусто — только «Продолжить» и «Отмена».</param>
        /// <param name="canApplyToAll">Показать «Применить ко всем».</param>
        /// <returns>Номер варианта и нажато ли «Применить ко всем»; <c>null</c> — отмена.</returns>
        Task<(int Option, bool ForAll)?> AskAsync(
            string title,
            string text,
            IReadOnlyList<string> options,
            bool canApplyToAll
        );
    }
}
