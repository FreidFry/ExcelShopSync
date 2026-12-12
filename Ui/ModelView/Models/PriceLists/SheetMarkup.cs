using Core.Entity;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Разметка одного листа: превращает клики по ячейкам в блоки и пары колонок.</summary>
    public class SheetMarkup
    {
        // К каким товарам относятся следующие клики по ценам: артикулы, отмеченные последними подряд в одной строке.
        private readonly List<ColumnPair> _marked = [];
        private int _markedRow;

        // После клика по значению следующий артикул начинает новый ряд.
        private bool _hasValueClick;

        public SheetMarkup(string sheet, IEnumerable<LayoutBlock> blocks) =>
            // Копия: правка не должна менять сохранённую разметку до нажатия «Сохранить».
            Layout = new SheetLayout { Sheet = sheet, Blocks = [.. blocks.Select(Copy)] };

        public SheetLayout Layout { get; }

        public bool HasProblems => Layout.Blocks.Exists(HasProblem);

        public static bool HasProblem(LayoutBlock block) => block.Pairs.Exists(p => !p.HasValues);

        /// <returns><c>false</c>, если отмечать нечего: выше нет артикула, к которому отнести колонку.</returns>
        public bool Click(MarkTool tool, int row, int column)
        {
            var block = BlockAt(row);
            var startsHere = block?.StartRow == row;
            switch (tool)
            {
                case MarkTool.Article:
                    // Колонка здесь и так артикул: новый блок повторил бы её, но остался бы без цены.
                    if (!startsHere && block?.Pairs.Find(p => p.Article == column) is { } same)
                    {
                        MarkArticle(same, row);
                        return true;
                    }
                    if (block == null || !startsHere)
                        block = Insert(row);
                    ToggleArticle(block, row, column);
                    return true;

                case MarkTool.Stop:
                    if (block == null || !startsHere)
                        Insert(row);
                    else if (block.Pairs.Count == 0)
                        Layout.Blocks.Remove(block);
                    else
                        block.Pairs.Clear();
                    return true;

                default:
                    return block != null && ToggleValue(block, tool, row, column);
            }
        }

        public void Remove(LayoutBlock block) => Layout.Blocks.Remove(block);

        /// <summary>Чем программа считает ячейку; <c>null</c> — не использует.</summary>
        public MarkTool? RoleAt(int row, int column)
        {
            if (Layout.Blocks.Count == 0)
                return null;
            if (BlockAt(row) is not { Pairs.Count: > 0 } block)
                return MarkTool.Stop;
            foreach (var pair in block.Pairs)
            {
                if (pair.Article == column)
                    return MarkTool.Article;
                if (pair.Price == column)
                    return MarkTool.Price;
                if (pair.Quantity == column)
                    return MarkTool.Quantity;
                if (pair.Availability == column)
                    return MarkTool.Availability;
            }
            return null;
        }

        private LayoutBlock? BlockAt(int row) => Layout.Blocks.FindLast(b => b.StartRow <= row);

        private LayoutBlock Insert(int row)
        {
            var block = new LayoutBlock { StartRow = row };
            var index = Layout.Blocks.FindIndex(b => b.StartRow > row);
            Layout.Blocks.Insert(index < 0 ? Layout.Blocks.Count : index, block);
            return block;
        }

        private void MarkArticle(ColumnPair pair, int row)
        {
            if (_hasValueClick || row != _markedRow)
                _marked.Clear();
            (_hasValueClick, _markedRow) = (false, row);
            if (!_marked.Contains(pair))
                _marked.Add(pair);
        }

        private void ToggleArticle(LayoutBlock block, int row, int column)
        {
            if (block.Pairs.RemoveAll(p => p.Article == column) > 0)
            {
                if (block.Pairs.Count == 0)
                    Layout.Blocks.Remove(block);
                return;
            }
            ClearValue(block, column);
            var pair = new ColumnPair { Article = column };
            block.Pairs.Add(pair);
            MarkArticle(pair, row);
        }

        /// <summary>К какому товару отнести отмеченную колонку.</summary>
        private ColumnPair FindPair(LayoutBlock block, MarkTool tool, int row, int column)
        {
            var nearest = block.Pairs.OrderBy(p => p.Article).LastOrDefault(p => p.Article < column) ?? block.Pairs[0];
            var marked = _marked.FindAll(block.Pairs.Contains);
            if (marked.Count == 0)
                return nearest;
            // Артикул отмечали давно и значение у него уже есть — значит, речь не о нём.
            if (marked.Count == 1)
                return row == _markedRow || Get(marked[0], tool) == null ? marked[0] : nearest;

            // Отметили несколько артикулов подряд: колонка между ними — того, что слева, а остальные идут по порядку —
            // первая цена первому артикулу, вторая второму.
            var isBetween = nearest.Article < column && marked.Contains(nearest) && marked.Exists(p => p.Article > column);
            if (isBetween && Get(nearest, tool) == null)
                return nearest;
            return marked.Find(p => Get(p, tool) == null) ?? nearest;
        }

        private bool ToggleValue(LayoutBlock block, MarkTool tool, int row, int column)
        {
            if (block.Pairs.Count == 0 || block.Pairs.Exists(p => p.Article == column))
                return false;

            if (block.Pairs.Find(p => Get(p, tool) == column) is { } marked)
            {
                // Снять отметку можно там, где блок начинается: ниже это был бы случайный щелчок по уже отмеченному.
                if (row == block.StartRow)
                    Set(marked, tool, null);
                return true;
            }

            var pair = FindPair(block, tool, row, column);
            _hasValueClick = true;

            // Колонка меняется посреди блока: строки выше должны читаться как прежде.
            if (row > block.StartRow && (Get(pair, tool) != null || block.Pairs.Exists(p => IsValue(p, column))))
            {
                var index = block.Pairs.IndexOf(pair);
                var next = Insert(row);
                next.Pairs.AddRange(Copy(block).Pairs);
                (block, pair) = (next, next.Pairs[index]);
                _marked.Clear();
                _marked.Add(pair);
                _markedRow = row;
            }
            ClearValue(block, column);
            Set(pair, tool, column);
            return true;
        }

        private static bool IsValue(ColumnPair pair, int column) =>
            pair.Price == column || pair.Quantity == column || pair.Availability == column;

        private static void ClearValue(LayoutBlock block, int column)
        {
            foreach (var pair in block.Pairs)
                foreach (var tool in (MarkTool[])[MarkTool.Price, MarkTool.Quantity, MarkTool.Availability])
                    if (Get(pair, tool) == column)
                        Set(pair, tool, null);
        }

        private static int? Get(ColumnPair pair, MarkTool tool) =>
            tool switch
            {
                MarkTool.Price => pair.Price,
                MarkTool.Quantity => pair.Quantity,
                _ => pair.Availability,
            };

        private static void Set(ColumnPair pair, MarkTool tool, int? column)
        {
            switch (tool)
            {
                case MarkTool.Price:
                    pair.Price = column;
                    break;
                case MarkTool.Quantity:
                    pair.Quantity = column;
                    break;
                default:
                    pair.Availability = column;
                    break;
            }
        }

        private static LayoutBlock Copy(LayoutBlock block) =>
            new()
            {
                StartRow = block.StartRow,
                Pairs =
                [
                    .. block.Pairs.Select(p => new ColumnPair
                    {
                        Article = p.Article,
                        Price = p.Price,
                        Quantity = p.Quantity,
                        Availability = p.Availability,
                    }),
                ],
            };
    }
}
