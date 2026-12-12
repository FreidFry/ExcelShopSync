using Core.Objects;
using Ui.ModelView.Models.PriceLists;

namespace Ui.ModelView.View
{
    public record SheetView(
        string Name,
        string Summary,
        bool IsEmpty,
        bool IsArticleMissing,
        IReadOnlyList<RecognizedColumn> Recognized,
        IReadOnlyList<string> Others,
        IReadOnlyList<PreviewColumn> Columns,
        IReadOnlyList<GridRow> Rows,
        IReadOnlyDictionary<Cell, (Cell First, Cell Last)> Merges,
        bool IsCut
    )
    {
        public bool HasOthers => Others.Count > 0;
    }
}
