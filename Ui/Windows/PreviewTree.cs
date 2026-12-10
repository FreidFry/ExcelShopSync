using System.Collections.ObjectModel;
using System.Globalization;
using Core.Reports;

namespace Ui.Windows
{
    /// <summary>
    /// Дерево «файл → лист → артикул → записи», развёрнутое в плоский список для одной виртуализированной
    /// таблицы: так колонки остаются выровненными, а тысячи строк не создают тысячи контролов.
    /// Раскрытие и сворачивание вставляют и убирают строки на месте, без пересборки списка.
    /// </summary>
    public sealed class PreviewTree
    {
        public ObservableCollection<IPreviewNode> Visible { get; } = [];
        public List<PreviewGroup> Files { get; } = [];

        public static PreviewTree ForChanges(IEnumerable<CellChange> changes, PreviewLabels labels)
        {
            var tree = new PreviewTree(labels);
            foreach (var file in changes.GroupBy(c => c.FilePath).OrderBy(g => g.First().FileName))
            {
                var sheets = file.GroupBy(c => c.SheetName)
                    .Select(sheet =>
                    {
                        var articles = sheet.GroupBy(c => c.Article ?? string.Empty)
                            .OrderByDescending(g => g.Max(Abs))
                            .ThenBy(g => g.Min(c => c.Row))
                            .Select(article => tree.ArticleNode(article.OrderBy(c => c.Row).ThenBy(c => c.Column).ToList()))
                            .ToList();
                        return tree.Group(1, sheet.Key, articles, sheet.ToList());
                    })
                    .ToList<IPreviewNode>();
                tree.Files.Add(tree.Group(0, file.First().FileName, sheets, file.ToList()));
            }
            tree.Fill();
            return tree;
        }

        public static PreviewTree ForSkipped(IEnumerable<SkippedRow> skipped, Func<SkipReason, string> reason, PreviewLabels labels)
        {
            var tree = new PreviewTree(labels);
            foreach (var file in skipped.GroupBy(s => s.FilePath).OrderBy(g => g.First().FileName))
            {
                var sheets = file.GroupBy(s => s.SheetName)
                    .Select(sheet =>
                    {
                        var articles = sheet.GroupBy(s => s.Article ?? string.Empty)
                            .OrderBy(g => g.Min(s => s.Row))
                            .Select(article =>
                            {
                                var items = article.OrderBy(s => s.Row).ToList();
                                var rows = items
                                    .Select(s => (IPreviewNode)new SkippedRowView(3, s.Row, s.Article, s.Column, s.Value, reason(s.Reason)))
                                    .ToList();
                                return rows.Count == 1
                                    ? Lift(rows[0])
                                    : tree.ArticleGroup(items[0].Article, rows, items.Select(s => s.Row), items.Select(s => s.Column), null);
                            })
                            .ToList();
                        return tree.NewGroup(1, labels.Sheet, sheet.Key, articles, sheet.Count(), null);
                    })
                    .ToList<IPreviewNode>();
                tree.Files.Add(tree.NewGroup(0, labels.File, file.First().FileName, sheets, file.Count(), null));
            }
            tree.Fill();
            return tree;
        }

        private readonly PreviewLabels _labels;

        public PreviewTree()
            : this(PreviewLabels.Plain) { }

        private PreviewTree(PreviewLabels labels) => _labels = labels;

        private IPreviewNode ArticleNode(List<CellChange> changes)
        {
            var rows = changes.Select(c => (IPreviewNode)ToRow(c, 3)).ToList();
            // Одно изменение у артикула — показываем обычной строкой, раскрывать там нечего.
            return rows.Count == 1
                ? Lift(rows[0])
                : ArticleGroup(changes[0].Article, rows, changes.Select(c => c.Row), changes.Select(c => c.Column), MaxPercent(changes));
        }

        private PreviewGroup ArticleGroup(string? article, List<IPreviewNode> rows, IEnumerable<int> rowNumbers, IEnumerable<string?> columns, decimal? max)
        {
            var title = string.IsNullOrWhiteSpace(article) ? _labels.NoArticle : article;
            return NewGroup(2, _labels.Article, title, rows, rows.Count, max, JoinRows(rowNumbers), Join(columns));
        }

        private PreviewGroup Group(int level, string title, List<IPreviewNode> children, List<CellChange> all) =>
            NewGroup(level, level == 0 ? _labels.File : _labels.Sheet, title, children, all.Count, MaxPercent(all));

        private PreviewGroup NewGroup(int level, string kind, string title, List<IPreviewNode> children, int count, decimal? max,
            string? row = null, string? column = null) =>
            new(level, title, children, isExpanded: level < 2, Toggle)
            {
                Kind = kind,
                Count = count,
                CountText = string.Format(CultureInfo.CurrentCulture, _labels.CountFormat, count),
                Row = row,
                Column = column,
                Percent = max is null ? string.Empty : string.Format(CultureInfo.CurrentCulture, _labels.MaxFormat, FormatPercent(max)),
                IsBig = IsBigChange(max),
                Sign = Math.Sign(max ?? 0),
            };

        private static decimal? MaxPercent(IEnumerable<CellChange> changes) =>
            changes.Select(c => c.PercentChange).Where(p => p.HasValue).Select(p => p!.Value)
                .OrderByDescending(Math.Abs).Cast<decimal?>().FirstOrDefault();

        // Номера строк группы: «10, 11», а при длинном списке — первые три и многоточие.
        private static string JoinRows(IEnumerable<int> rows)
        {
            var list = rows.Distinct().Order().ToList();
            var text = string.Join(", ", list.Take(3));
            return list.Count > 3 ? text + ", …" : text;
        }

        // Одиночная запись поднимается на уровень артикула.
        private static IPreviewNode Lift(IPreviewNode node) => node switch
        {
            ChangeRow c => c with { Level = 2 },
            SkippedRowView s => s with { Level = 2 },
            _ => node,
        };

        private static ChangeRow ToRow(CellChange c, int level) =>
            new(level, c.Row, c.Article, c.Column, c.OldValue, c.NewValue, FormatPercent(c.PercentChange), IsBigChange(c.PercentChange))
            {
                Sign = Math.Sign(c.PercentChange ?? 0),
            };

        private static decimal Abs(CellChange c) => c.PercentChange.HasValue ? Math.Abs(c.PercentChange.Value) : -1;

        private static string Join(IEnumerable<string?> columns) =>
            string.Join(", ", columns.Where(c => !string.IsNullOrEmpty(c)).Distinct());

        private static string FormatPercent(decimal? p) =>
            p is { } v ? v.ToString("+0.#;-0.#;0", CultureInfo.CurrentCulture) : string.Empty;

        private static bool IsBigChange(decimal? p) => p is { } v && Math.Abs(v) >= RunPreviewWindow.BigChangePercent;

        private void Fill()
        {
            foreach (var file in Files)
                AddVisible(file, Visible.Count);
        }

        // Добавляет узел и раскрытых потомков начиная с позиции index; возвращает следующую позицию.
        private int AddVisible(IPreviewNode node, int index)
        {
            Visible.Insert(index++, node);
            if (node is PreviewGroup { IsExpanded: true } group)
                foreach (var child in group.Children)
                    index = AddVisible(child, index);
            return index;
        }

        private void Toggle(PreviewGroup group)
        {
            var index = Visible.IndexOf(group);
            if (index < 0)
                return;

            if (group.IsExpanded)
            {
                foreach (var child in group.Children)
                    index = AddVisible(child, index + 1) - 1;
                return;
            }

            // Свернули — убираем всё, что ниже по уровню, до следующей строки того же или верхнего уровня.
            while (index + 1 < Visible.Count && Visible[index + 1].Level > group.Level)
                Visible.RemoveAt(index + 1);
        }
    }
}
