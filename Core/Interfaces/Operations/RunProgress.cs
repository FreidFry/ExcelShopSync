namespace Core.Interfaces.Operations
{
    public enum RunStage
    {
        Loading,
        Preparing,
        Task,
        Report,
        Saving,
    }

    /// <summary>Ход выполнения запуска для полосы прогресса.</summary>
    /// <param name="TaskName">Имя задачи (<c>TaskAttribute.Name</c>) для стадии <see cref="RunStage.Task"/>.</param>
    /// <param name="TaskIndex">Номер задачи, с 1.</param>
    /// <param name="Row">Сколько строк текущего листа уже пройдено.</param>
    public sealed record RunProgress(
        RunStage Stage,
        string? TaskName = null,
        int TaskIndex = 0,
        int TaskCount = 0,
        int Row = 0,
        int RowCount = 0
    );
}
