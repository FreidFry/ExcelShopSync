using Core.Interfaces.Common;

namespace Tests
{
    /// <summary>Отвечает на вопросы запуска по очереди; когда ответы кончились — первым вариантом. <c>null</c> — отмена.</summary>
    internal sealed class TestQuestionDialog(params (int Option, bool ForAll)?[] answers) : IQuestionDialog
    {
        private readonly Queue<(int, bool)?> _answers = new(answers);

        public List<(string Text, string[] Options, bool CanApplyToAll)> Asked { get; } = [];

        public Task<(int Option, bool ForAll)?> AskAsync(string title, string text, IReadOnlyList<string> options, bool canApplyToAll)
        {
            Asked.Add((text, [.. options], canApplyToAll));
            return Task.FromResult(_answers.TryDequeue(out var answer) ? answer : (0, false));
        }
    }
}
