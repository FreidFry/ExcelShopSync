using Avalonia;

namespace Ui.Windows
{
    public sealed record SkippedRowView(
        int Level,
        int Row,
        string? Article,
        string? Column,
        string? Value,
        string Reason
    ) : IPreviewNode
    {
        public Thickness Indent => new(Level * 20, 0, 0, 0);
    }
}
