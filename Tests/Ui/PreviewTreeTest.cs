using Core.Reports;
using Ui.Windows;

namespace Tests.Ui
{
    public class PreviewTreeTest
    {
        private static CellChange Change(string file, string sheet, int row, string? article, string column, decimal? percent) =>
            new($"C:/{file}", file, sheet, row, article, column, "1", "2", percent);

        private static PreviewTree Tree() =>
            PreviewTree.ForChanges(
                [
                    Change("b.xlsx", "S1", 2, "A1", "Price", 10),
                    Change("b.xlsx", "S1", 2, "A1", "Quantity", null),
                    Change("b.xlsx", "S1", 3, "A2", "Price", 80),
                    Change("a.xlsx", "S1", 5, null, "Price", 5),
                ],
                PreviewLabels.Plain
            );

        [Fact]
        public void GroupsByFileSheetArticle()
        {
            var tree = Tree();

            Assert.Equal(["a.xlsx", "b.xlsx"], tree.Files.Select(f => f.Title));
            var b = tree.Files[1];
            Assert.Equal(3, b.Count);
            Assert.True(b.IsBig);

            var sheet = Assert.IsType<PreviewGroup>(Assert.Single(b.Children));
            // Сначала артикул с самым крупным изменением; одиночное изменение — обычная строка.
            var big = Assert.IsType<ChangeRow>(sheet.Children[0]);
            Assert.Equal("A2", big.Article);
            Assert.Equal(2, big.Level);
            var a1 = Assert.IsType<PreviewGroup>(sheet.Children[1]);
            Assert.Equal("A1", a1.Title);
            Assert.Equal("Price, Quantity", a1.Column);
            Assert.Equal("2", a1.Row);
            Assert.Equal("+10", a1.Percent);
            Assert.False(a1.IsExpanded);

            var noArticle = Assert.IsType<PreviewGroup>(Assert.Single(tree.Files[0].Children));
            Assert.Equal(5, Assert.IsType<ChangeRow>(Assert.Single(noArticle.Children)).Row);
        }

        [Fact]
        public void ExpandAndCollapse_InsertAndRemoveRowsInPlace()
        {
            var tree = Tree();
            // a.xlsx, S1, строка; b.xlsx, S1, A2, группа A1.
            Assert.Equal(7, tree.Visible.Count);

            var a1 = (PreviewGroup)tree.Visible[6];
            a1.IsExpanded = true;
            Assert.Equal(9, tree.Visible.Count);
            Assert.All(tree.Visible.Skip(7), n => Assert.Equal(3, n.Level));

            var fileB = tree.Files[1];
            fileB.IsExpanded = false;
            Assert.Equal(4, tree.Visible.Count);
            Assert.Same(fileB, tree.Visible[^1]);

            // Повторное раскрытие файла возвращает и раскрытый артикул.
            fileB.IsExpanded = true;
            Assert.Equal(9, tree.Visible.Count);
        }

        [Fact]
        public void Skipped_GroupsRepeatedArticles()
        {
            var tree = PreviewTree.ForSkipped(
                [
                    new("C:/a.xlsx", "a.xlsx", "S1", 2, "X", "Price", "abc", SkipReason.NotANumber),
                    new("C:/a.xlsx", "a.xlsx", "S1", 2, "X", "Quantity", "?", SkipReason.NotANumber),
                    new("C:/a.xlsx", "a.xlsx", "S1", 4, "Y", null, null, SkipReason.NotFoundInSource),
                ],
                r => r.ToString(),
                PreviewLabels.Plain
            );

            var sheet = (PreviewGroup)Assert.Single(tree.Files[0].Children);
            Assert.IsType<PreviewGroup>(sheet.Children[0]);
            Assert.IsType<SkippedRowView>(sheet.Children[1]);
        }

        [Fact]
        public void Page_FiltersByReasonAndSearch_AndResets()
        {
            List<SkippedRow> items =
            [
                new("C:/a.xlsx", "a.xlsx", "S1", 2, "X1", "Price", "abc", SkipReason.NotANumber),
                new("C:/a.xlsx", "a.xlsx", "S1", 3, "X2", null, null, SkipReason.NotFoundInSource),
                new("C:/a.xlsx", "a.xlsx", "S1", 4, "Y1", null, null, SkipReason.NotFoundInSource),
            ];
            var reasons = PreviewFilter<SkippedRow>.By(items, "all", s => s.Reason.ToString(), s => s.Reason.ToString());
            var files = PreviewFilter<SkippedRow>.By(items, "files", s => s.FilePath, s => s.FileName);
            var page = new PreviewPage<SkippedRow>(items, rows => rows.ToList(), s => [s.Article], [reasons, files], "{0}/{1}");
            IEnumerable<int> Rows() => page.Rows!.Cast<SkippedRow>().Select(s => s.Row);

            Assert.Equal(["all", "NotFoundInSource (2)", "NotANumber (1)"], reasons.Options);
            // Один файл — выбирать не из чего.
            Assert.False(files.IsVisible);
            Assert.Equal([2, 3, 4], Rows());

            reasons.Selected = "NotFoundInSource (2)";
            Assert.Equal([3, 4], Rows());
            page.Search = "x";
            Assert.Equal([3], Rows());
            Assert.Equal("1/3", page.FoundText);

            ((System.Windows.Input.ICommand)page.ResetCommand).Execute(null);
            Assert.Equal([2, 3, 4], Rows());
            Assert.False(page.IsFiltered);
        }
    }
}
