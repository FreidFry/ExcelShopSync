namespace Core.Interfaces.Operations
{
    /// <summary>Ход выполнения запуска для полосы прогресса.</summary>
    /// <param name="FileName">Обрабатываемый файл для стадии <see cref="RunStage.Processing"/>.</param>
    /// <param name="FileIndex">Номер файла, с 1.</param>
    /// <param name="Row">Сколько строк текущего листа уже пройдено.</param>
    public sealed record RunProgress(
        RunStage Stage,
        string? FileName = null,
        int FileIndex = 0,
        int FileCount = 0,
        int Row = 0,
        int RowCount = 0
    );
}
