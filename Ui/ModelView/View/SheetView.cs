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
        IReadOnlyList<List<string>> Rows
    )
    {
        public bool HasOthers => Others.Count > 0;
    }
}
