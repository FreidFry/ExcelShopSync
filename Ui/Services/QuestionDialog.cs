using Avalonia.Threading;
using Core.Interfaces.Common;
using Ui.Interfaces;
using Ui.Windows;

namespace Ui.Services
{
    /// <summary>Показывает вопрос запуска в <see cref="QuestionWindow"/>.</summary>
    public class QuestionDialog(IWindowPresenter windowPresenter) : IQuestionDialog
    {
        public Task<(int Option, bool ForAll)?> AskAsync(
            string title,
            string text,
            IReadOnlyList<string> options,
            bool canApplyToAll
        )
        {
            // Спрашивающий ждёт ответа, не отпуская поток: в UI-потоке программа зависла бы навсегда.
            if (Dispatcher.UIThread.CheckAccess())
                throw new InvalidOperationException("Run questions must be asked from a background thread.");

            return Dispatcher.UIThread.InvokeAsync(async () =>
            {
                var window = new QuestionWindow(title, text, options, canApplyToAll);
                // Если приложение свёрнуто, окно показывается не модально и ShowDialogAsync возвращается сразу.
                var closed = new TaskCompletionSource();
                window.Closed += (_, _) => closed.TrySetResult();
                await windowPresenter.ShowDialogAsync(window);
                await closed.Task;
                return window.Answer;
            });
        }
    }
}
