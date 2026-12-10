using Avalonia;

namespace Ui.Windows
{
    public sealed record ChangeRow(
        int Level,
        int Row,
        string? Article,
        string Column,
        string? Old,
        string? New,
        string Percent,
        bool IsBig
    ) : IPreviewNode
    {
        public Thickness Indent => new(Level * 20, 0, 0, 0);

        /// <summary>Знак изменения: 1 — выросло, -1 — уменьшилось, 0 — не число или без изменения.</summary>
        public int Sign { get; init; }
        public bool IsUp => Sign > 0;
        public bool IsDown => Sign < 0;
    }
}
