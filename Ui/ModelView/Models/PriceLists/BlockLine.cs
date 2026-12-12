using Core.Entity;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Описание блока разметки под таблицей.</summary>
    public record BlockLine(LayoutBlock Block, string Text, IReadOnlyList<PairLine> Pairs);
}
