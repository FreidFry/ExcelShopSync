using Core.Exceptions;
using Core.Interfaces.Common;

namespace Business.Pipeline
{
    /// <summary>
    /// Вопросы пользователю по ходу запуска. Ответ возвращается туда, где спросили, и что с ним делать, решает сама
    /// задача. «Отмена» прерывает весь запуск (<see cref="RunCancelledException"/>). Один экземпляр на запуск:
    /// «Применить ко всем» на следующий не переходит.
    /// </summary>
    /// <remarks>
    /// Спрашивать можно в <see cref="ISyncOperation.Start"/>, <see cref="ISyncOperation.OpenSheet"/>, обработчике строки
    /// и <see cref="ISyncOperation.AfterPass"/>: они идут в фоновом потоке, и он просто ждёт ответа. В
    /// <see cref="ISyncOperation.BeforeSave"/> нельзя — это UI-поток, окно в нём не открылось бы.
    /// </remarks>
    public class RunQuestions(IQuestionDialog dialog, ILogger logger, RunTimings timings)
    {
        private readonly Dictionary<string, object> _forAll = [];

        /// <returns>Значение выбранного варианта.</returns>
        public T Ask<T>(RunQuestion<T> question)
            where T : notnull
        {
            if (question.Options.Count == 0)
                throw new ArgumentException("Question has no options.", nameof(question));

            // Среди вариантов этого вопроса прежнего ответа может не быть — тогда спрашиваем заново.
            if (
                question.RepeatKey is { } key
                && _forAll.TryGetValue(key, out var saved)
                && question.Options.Any(o => o.Value.Equals(saved))
            )
                return (T)saved;

            var (option, forAll) = Show(
                question.Title,
                question.Text,
                [.. question.Options.Select(o => o.Text)],
                question.RepeatKey != null
            );
            var answer = question.Options[option];
            logger.LogInfo($"Question \"{question.Title}\": {answer.Text}{(forAll ? " (for all)" : "")}");
            if (forAll && question.RepeatKey != null)
                _forAll[question.RepeatKey] = answer.Value;
            return answer.Value;
        }

        /// <summary>Вопрос «Продолжить или отменить запуск».</summary>
        public void Confirm(string title, string text) => Show(title, text, [], canApplyToAll: false);

        private (int Option, bool ForAll) Show(string title, string text, IReadOnlyList<string> options, bool canApplyToAll)
        {
            // Время ответа — не время задачи.
            var reply = timings.Measure(
                RunTimings.Waiting,
                () => dialog.AskAsync(title, text, options, canApplyToAll).GetAwaiter().GetResult()
            );
            if (reply is { } answer)
                return answer;
            logger.LogInfo($"Question \"{title}\": cancelled");
            throw new RunCancelledException();
        }
    }
}
