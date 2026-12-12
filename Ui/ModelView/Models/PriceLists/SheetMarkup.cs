using Core.Entity;

namespace Ui.ModelView.Models.PriceLists
{
    /// <summary>Разметка одного листа: превращает клики по ячейкам в блоки и пары колонок.</summary>
    public class SheetMarkup
    {
        private static readonly MarkTool[] Values = [MarkTool.Price, MarkTool.Quantity, MarkTool.Availability];

        // К каким товарам относятся следующие клики по ценам: артикулы, отмеченные последними подряд в одной строке.
        private readonly List<ColumnPair> _marked = [];
        private int _markedRow;

        // После клика по значению следующий артикул начинает новый ряд.
        private bool _hasValueClick;

        // Для выбранного артикула эти колонки уже указаны: следующая такая же — для другого товара.
        private readonly HashSet<MarkTool> _filled = [];

        // Общая колонка значения: в неё возвращаются сдвинутые строки. В файле разметки её нет — там её заменяет первая.
        private readonly Dictionary<(int Article, MarkTool Tool), int> _common = [];

        // Выбран в списке, а не щелчком в таблице: колонку ему можно указать и щелчком по строке, которая не читается.
        private bool _isWholeBlock;

        public SheetMarkup(string sheet, IEnumerable<LayoutBlock> blocks) =>
            // Копия: правка не должна менять сохранённую разметку до нажатия «Сохранить».
            Layout = new SheetLayout { Sheet = sheet, Blocks = [.. blocks.Select(Copy)] };

        public SheetLayout Layout { get; }

        // Артикул, который выбрал пользователь: следующие цена, количество и наличие — его.
        private ColumnPair? _selected;

        /// <summary>
        /// Чью колонку отметит следующий щелчок; <c>null</c> — решит место щелчка. Выбранный артикул уступает тем, у кого
        /// такой колонки ещё нет, а если она есть у всех — щелчок исправляет её у него же.
        /// </summary>
        public ColumnPair? GetTarget(MarkTool tool) =>
            tool is MarkTool.Price or MarkTool.Quantity or MarkTool.Availability
            && _selected is { } pair
            && Layout.Blocks.Find(b => b.Pairs.Contains(pair)) is { } block
            && (!_filled.Contains(tool) || block.Pairs.TrueForAll(p => Get(p, tool) != null))
                ? pair
                : null;

        public bool HasProblems => Layout.Blocks.Exists(HasProblem);

        public static bool HasProblem(LayoutBlock block) => block.Pairs.Exists(p => !p.HasValues);

        /// <summary>
        /// Копия разметки без недоделанных артикулов; <c>null</c> — готовых на листе нет. Блок, где не осталось ни одного,
        /// сохраняется пустым: иначе его строки читались бы по колонкам блока выше.
        /// </summary>
        public SheetLayout? GetFinished()
        {
            List<LayoutBlock> blocks = [.. Layout.Blocks.Select(Copy)];
            foreach (var block in blocks)
                block.Pairs.RemoveAll(p => !p.HasValues);
            return blocks.Exists(b => b.Pairs.Count > 0) ? new SheetLayout { Sheet = Layout.Sheet, Blocks = blocks } : null;
        }

        /// <summary>Выбирает артикул блока, к которому пойдут следующие колонки.</summary>
        public void Select(ColumnPair pair) => Select(pair, isWholeBlock: true);

        private void Select(ColumnPair pair, bool isWholeBlock)
        {
            _selected = pair;
            _isWholeBlock = isWholeBlock;
            _filled.Clear();
        }

        /// <summary>Убирает артикул вместе с его колонками.</summary>
        public void Remove(ColumnPair pair)
        {
            if (Layout.Blocks.Find(b => b.Pairs.Contains(pair)) is not { } block)
                return;
            block.Pairs.Remove(pair);
            Join();
            if (_selected == pair)
                _selected = null;
        }

        /// <summary>
        /// Артикул отмечает колонку с этой строки до следующего блока, а цену, количество и наличие — во всех строках
        /// своего артикула, в какой бы из них ни щёлкнули.
        /// </summary>
        /// <returns><c>false</c>, если в этой строке нет артикула, к которому отнести колонку, или снимать нечего.</returns>
        public bool Click(MarkTool tool, int row, int column)
        {
            if (tool == MarkTool.Erase)
                return Erase(row, column);
            var block = BlockAt(row);
            if (tool == MarkTool.Article)
            {
                // Колонка здесь и так артикул: щелчок выбирает его, чтобы указать его цену.
                if (block?.Pairs.Find(p => p.Article == column) is { } same)
                {
                    _marked.Clear();
                    MarkArticle(same, row);
                    Select(same, isWholeBlock: false);
                    return true;
                }
                if (block?.StartRow != row)
                    block = Insert(row);
                AddArticle(block, row, column);
                return true;
            }

            if (GetTarget(tool) is { } target)
            {
                var own = Layout.Blocks.Find(b => b.Pairs.Contains(target))!;
                // Щелчок в строках другого диапазона — про его артикул, а не про выбранный.
                if (IsOwnRow(own, target, block))
                {
                    if (own.Pairs.Exists(p => p.Article == column))
                        return false;
                    SetRange(own, target.Article, tool, column, isShared: true, isSwap: true);
                    Finish(tool);
                    return true;
                }
            }

            _selected = null;
            if (block == null || block.Pairs.Count == 0 || block.Pairs.Exists(p => p.Article == column))
                return false;
            List<int> owners = [.. block.Pairs.Where(p => Get(p, tool) == column).Select(p => p.Article)];
            var isShared = owners.Count > 0;
            if (!isShared)
                owners.Add(FindPair(block, tool, row, column).Article);
            foreach (var article in owners)
                SetRange(block, article, tool, column, isShared, isSwap: !isShared);
            Join();
            _hasValueClick = true;
            return true;
        }

        /// <summary>
        /// Снимает отметку: артикул — вместе с его колонками, значение — во всём диапазоне артикула. Сдвинутый кусок
        /// не убирает, а возвращает в общую колонку.
        /// </summary>
        /// <returns><c>false</c>, если ячейка не отмечена.</returns>
        public bool Erase(int row, int column)
        {
            if (BlockAt(row) is not { } block || RoleAt(row, column) is not { } role)
                return false;
            var article = role == MarkTool.Article ? column : block.Pairs.Find(p => Get(p, role) == column)!.Article;
            var range = RangeOf(block, article);
            if (role != MarkTool.Article && Common(range, article, role) != column)
            {
                var (first, last) = (range.IndexOf(block), range.IndexOf(block));
                while (first > 0 && IsShifted(range[first - 1]))
                    first--;
                while (last < range.Count - 1 && IsShifted(range[last + 1]))
                    last++;
                range = range[first..(last + 1)];
            }
            return EraseRows(range[0].StartRow, EndOf(range[^1].StartRow), column);

            bool IsShifted(LayoutBlock b) => b.Pairs.Exists(p => p.Article == article && Get(p, role) == column);
        }

        /// <summary>То же, что <see cref="Erase"/>, но только в указанных строках.</summary>
        public bool EraseRows(int first, int last, int column)
        {
            Isolate(first, last);
            var isErased = false;
            List<(ColumnPair Pair, MarkTool Tool, int? Column)> changes = [];
            foreach (var block in BlocksIn(first, last))
            {
                foreach (var pair in block.Pairs)
                    foreach (var tool in Values.Where(t => Get(pair, t) == column))
                    {
                        var common = Common(RangeOf(block, pair.Article), pair.Article, tool);
                        changes.Add((pair, tool, common != column && CanHold(block, tool, common) ? common : null));
                    }
                isErased |= block.Pairs.Exists(p => p.Article == column);
            }
            // Общую колонку считаем до изменений: иначе первый же снятый кусок сменил бы её для остальных.
            foreach (var (pair, tool, value) in changes)
                Set(pair, tool, value);
            foreach (var block in BlocksIn(first, last))
                block.Pairs.RemoveAll(p => p.Article == column);
            Join();
            return isErased || changes.Count > 0;
        }

        /// <summary>
        /// Отмечает колонку только в строках <paramref name="first"/>–<paramref name="last"/>: ниже всё читается как
        /// прежде. <see cref="int.MaxValue"/> — до конца листа, сколько бы строк ни было в следующем файле.
        /// </summary>
        /// <param name="keepSkipped">Не отмечать артикулы в строках, которые не читаются.</param>
        /// <returns><c>false</c>, если в этих строках нет артикула, к которому отнести колонку, или снимать нечего.</returns>
        public bool MarkRows(MarkTool tool, int first, int last, int column, bool keepSkipped = false)
        {
            if (tool == MarkTool.Article)
            {
                MarkArticles(first, last, [column], keepSkipped);
                return true;
            }

            if (tool == MarkTool.Erase)
                return EraseRows(first, last, column);

            var selected = (GetTarget(tool) ?? FindShared(tool, first, column)?.Target)?.Article;
            int? article = null;
            var isMarked = false;
            Isolate(first, last);
            foreach (var block in BlocksIn(first, last))
            {
                if (block.Pairs.Count == 0 || block.Pairs.Exists(p => p.Article == column))
                    continue;

                isMarked = true;
                if (block.Pairs.Find(p => p.Article == selected) is { } own)
                {
                    KeepCommon(block, own);
                    ClearValue(block, column, except: tool);
                    Set(own, tool, column);
                    continue;
                }
                if (block.Pairs.Exists(p => Get(p, tool) == column))
                    continue;
                // Во всех блоках диапазона колонка достаётся одному и тому же артикулу, если он там есть.
                var pair = block.Pairs.Find(p => p.Article == article) ?? FindPair(block, tool, block.StartRow, column);
                article ??= pair.Article;
                KeepCommon(block, pair);
                ClearValue(block, column);
                Set(pair, tool, column);
            }
            Join();

            if (isMarked)
            {
                _hasValueClick = true;
                if (article == null && selected != null)
                    _filled.Add(tool);
                else
                    _selected = null;
            }
            return isMarked;

            // До сдвига: иначе общей стала бы колонка сдвинутого куска.
            void KeepCommon(LayoutBlock block, ColumnPair pair) =>
                _common[(pair.Article, tool)] = Common(RangeOf(block, pair.Article), pair.Article, tool) ?? column;
        }

        /// <summary>
        /// Отмечает несколько колонок сразу: артикулы — каждый своим товаром, значения — по порядку, первая колонка
        /// первому артикулу. Колонки, занятые другим, пропускает, кроме <paramref name="anchor"/>: её указали щелчком.
        /// </summary>
        /// <param name="last"><c>null</c> — как обычный щелчок: артикулы — до следующего блока, значения — во всех строках артикула.</param>
        /// <returns>Колонки, которым не хватило артикулов; <c>null</c> — артикулов в этих строках нет.</returns>
        public List<int>? MarkColumns(
            MarkTool tool,
            int first,
            int? last,
            IEnumerable<int> columns,
            int anchor,
            bool keepSkipped = false
        )
        {
            if (tool == MarkTool.Erase)
            {
                foreach (var column in columns)
                    _ = last is { } lastRow ? EraseRows(first, lastRow, column) : Erase(first, column);
                return [];
            }

            var end = last ?? EndOf(first);
            List<int> free = [.. columns.Where(c => c == anchor || !IsTaken(tool, first, end, c)).Order()];
            if (tool == MarkTool.Article)
            {
                MarkArticles(first, end, free, keepSkipped);
                return [];
            }

            var selected = GetTarget(tool);
            if (last == null)
            {
                var current = BlockAt(first);
                if (selected != null && Layout.Blocks.Find(b => b.Pairs.Contains(selected)) is { } own && IsOwnRow(own, selected, current))
                    current = own;
                if (current == null || current.Pairs.Count == 0)
                    return null;
                var (targets, rest) = Distribute(current, tool, free, selected?.Article);
                foreach (var (pair, column) in targets.Zip(rest))
                    SetRange(current, pair.Article, tool, column, isShared: false, isSwap: false);
                Join();
                (_selected, _hasValueClick) = (null, true);
                return [.. rest.Skip(targets.Count)];
            }

            List<int>? extra = null;
            Isolate(first, end);
            foreach (var block in BlocksIn(first, end).Where(b => b.Pairs.Count > 0))
            {
                var (targets, rest) = Distribute(block, tool, free, selected?.Article);
                foreach (var (pair, column) in targets.Zip(rest))
                {
                    ClearValue(block, column);
                    Set(pair, tool, column);
                }
                extra ??= [.. rest.Skip(targets.Count)];
            }
            Join();
            (_selected, _hasValueClick) = (null, true);
            return extra;
        }

        /// <summary>Копия вместе с тем, чей будет следующий щелчок.</summary>
        public SheetMarkup Clone()
        {
            var copy = new SheetMarkup(Layout.Sheet, Layout.Blocks)
            {
                _markedRow = _markedRow,
                _hasValueClick = _hasValueClick,
                _isWholeBlock = _isWholeBlock,
            };
            copy._filled.UnionWith(_filled);
            foreach (var (key, column) in _common)
                copy._common[key] = column;
            copy._marked.AddRange(_marked);
            copy._selected = _selected;
            for (var i = 0; i < Layout.Blocks.Count; i++)
                copy.Follow(Layout.Blocks[i], copy.Layout.Blocks[i]);
            return copy;
        }

        public bool IsSame(SheetMarkup other) =>
            Layout.Blocks.Count == other.Layout.Blocks.Count
            && Layout.Blocks.Zip(other.Layout.Blocks).All(b => b.First.StartRow == b.Second.StartRow && HasSamePairs(b.First, b.Second));

        private void MarkArticles(int first, int last, List<int> columns, bool keepSkipped)
        {
            // Как при щелчке: в первой строке блока это ещё один товар, ниже — новый блок.
            var isAdded = BlockAt(first) is { Pairs.Count: > 0 } current && current.StartRow == first;
            var isKnown = BlockAt(first)?.Pairs.Exists(p => p.Article == columns[^1]) == true;
            Isolate(first, last);
            List<(LayoutBlock Block, ColumnPair Pair)> pairs = [];
            foreach (var block in BlocksIn(first, last))
            {
                if (keepSkipped && block.Pairs.Count == 0)
                    continue;
                // Уже отмеченное не трогаем: у этих артикулов могут быть указаны цены.
                var added = columns.FindAll(c => !block.Pairs.Exists(p => p.Article == c));
                if (added.Count == 0)
                    continue;
                if (!isAdded)
                    block.Pairs.RemoveAll(p => !columns.Contains(p.Article));
                foreach (var column in added)
                {
                    ClearValue(block, column);
                    block.Pairs.Add(new ColumnPair { Article = column });
                    pairs.Add((block, block.Pairs[^1]));
                }
            }
            foreach (var (block, pair) in pairs)
                TakeCommon(block, pair);
            Join();

            _selected = null;
            foreach (var pair in (BlockAt(first)?.Pairs ?? []).Where(p => columns.Contains(p.Article)).ToList())
            {
                MarkArticle(pair, first);
                if (isKnown && columns.Count == 1)
                    Select(pair, isWholeBlock: false);
            }
        }

        /// <summary>
        /// Кому какая колонка: сначала артикулам, у которых её нет, а если она есть у всех — всем заново. Выбранный
        /// артикул — первый, следующие колонки — тем, кто правее него.
        /// </summary>
        private static (List<ColumnPair> Targets, List<int> Columns) Distribute(
            LayoutBlock block,
            MarkTool tool,
            List<int> columns,
            int? selected
        )
        {
            var rest = columns.FindAll(c => !block.Pairs.Exists(p => p.Article == c || Get(p, tool) == c));
            List<ColumnPair> ordered = [.. block.Pairs.OrderBy(p => p.Article)];
            if (ordered.Exists(p => p.Article == selected))
                return (ordered.FindAll(p => p.Article == selected || (p.Article > selected && Get(p, tool) == null)), rest);
            var empty = ordered.FindAll(p => Get(p, tool) == null);
            return (empty.Count == 0 && rest.Count == columns.Count ? ordered : empty, rest);
        }

        private bool IsTaken(MarkTool tool, int first, int last, int column) =>
            BlocksIn(first, last)
                .SelectMany(b => b.Pairs)
                .Any(p =>
                    p.Article == column
                        ? tool != MarkTool.Article
                        : IsValue(p, column) && (tool == MarkTool.Article || Get(p, tool) != column)
                );

        /// <summary>Убирает диапазон: строки возвращаются к тому, что над ними, а если артикулы там другие — не читаются.</summary>
        public void Remove(LayoutBlock block)
        {
            var index = Layout.Blocks.IndexOf(block);
            if (index > 0 && Articles(Layout.Blocks[index - 1]).SetEquals(Articles(block)))
                Layout.Blocks.RemoveAt(index);
            else
                block.Pairs.Clear();
            Join();

            static HashSet<int> Articles(LayoutBlock b) => [.. b.Pairs.Select(p => p.Article)];
        }

        private bool IsOwnRow(LayoutBlock own, ColumnPair pair, LayoutBlock? block) =>
            block is not { Pairs.Count: > 0 } ? _isWholeBlock : RangeOf(own, pair.Article).Contains(block);

        /// <summary>Блоки, по которым без перерыва идёт этот артикул.</summary>
        private List<LayoutBlock> RangeOf(LayoutBlock block, int article)
        {
            var blocks = Layout.Blocks;
            var (first, last) = (blocks.IndexOf(block), blocks.IndexOf(block));
            while (first > 0 && Has(blocks[first - 1]))
                first--;
            while (last < blocks.Count - 1 && Has(blocks[last + 1]))
                last++;
            return blocks[first..(last + 1)];

            bool Has(LayoutBlock b) => b.Pairs.Exists(p => p.Article == article);
        }

        /// <summary>Указывает колонку артикулу во всём его диапазоне.</summary>
        /// <param name="isShared">Колонка остаётся и у других: «Наличие» бывает одно на все варианты.</param>
        /// <param name="isSwap">Тот, у кого колонку забрали, получает взамен прежнюю колонку этого артикула.</param>
        private void SetRange(LayoutBlock block, int article, MarkTool tool, int column, bool isShared, bool isSwap)
        {
            foreach (var current in RangeOf(block, article))
            {
                if (current.Pairs.Exists(p => p.Article == column))
                    continue;
                var pair = current.Pairs.Find(p => p.Article == article)!;
                var old = Get(pair, tool);
                if (old == column)
                    continue;
                if (isSwap && old is { } free)
                    foreach (var other in current.Pairs)
                        foreach (var value in Values.Where(v => Get(other, v) == column))
                        {
                            Set(other, value, free);
                            _common[(other.Article, value)] = free;
                        }
                else
                    // У колонки один смысл: цена одного товара не может быть количеством другого.
                    ClearValue(current, column, except: isShared ? tool : null);
                Set(pair, tool, column);
            }
            _common[(article, tool)] = column;
        }

        /// <summary>
        /// Меняет местами цену, количество и наличие двух артикулов. Если они стоят в одних строках — во всём диапазоне,
        /// где идут вместе; если в разных — только между этими двумя диапазонами.
        /// </summary>
        /// <returns><c>false</c>, если в новых строках эти колонки заняты другим.</returns>
        public bool Swap(ColumnPair pair, ColumnPair other)
        {
            if (
                Layout.Blocks.Find(b => b.Pairs.Contains(pair)) is not { } block
                || Layout.Blocks.Find(b => b.Pairs.Contains(other)) is not { } otherBlock
            )
                return false;
            var (article, next) = (pair.Article, other.Article);
            if (article == next || !block.Pairs.Exists(p => p.Article == next) || !RangeOf(block, article).Contains(otherBlock))
            {
                if (!CanTake(block, pair, other) || !CanTake(otherBlock, other, pair))
                    return false;
                SwapValues(pair, other);
                Join();
                return true;
            }

            foreach (var current in RangeOf(block, article))
                if (current.Pairs.Find(p => p.Article == next) is { } second)
                    SwapValues(current.Pairs.Find(p => p.Article == article)!, second);
            foreach (var tool in Values)
            {
                var hasFirst = _common.Remove((article, tool), out var first);
                var hasSecond = _common.Remove((next, tool), out var second);
                if (hasFirst)
                    _common[(next, tool)] = first;
                if (hasSecond)
                    _common[(article, tool)] = second;
            }
            Join();
            return true;

            static void SwapValues(ColumnPair first, ColumnPair second)
            {
                foreach (var tool in Values)
                {
                    var column = Get(first, tool);
                    Set(first, tool, Get(second, tool));
                    Set(second, tool, column);
                }
            }

            static bool CanTake(LayoutBlock block, ColumnPair pair, ColumnPair source) =>
                Array.TrueForAll(
                    Values,
                    tool =>
                        Get(source, tool) is not { } column
                        || !block.Pairs.Exists(p =>
                            p.Article == column || (p != pair && IsValue(p, column) && Get(p, tool) != column)
                        )
                );
        }

        /// <summary>Колонка уже у другого артикула, а отмечают её этому: решает пользователь.</summary>
        /// <returns><c>null</c> — спрашивать не о чем.</returns>
        public (ColumnPair Target, List<ColumnPair> Owners)? FindShared(MarkTool tool, int row, int column)
        {
            var block = BlockAt(row);
            var target = GetTarget(tool);
            if (target != null && Layout.Blocks.Find(b => b.Pairs.Contains(target)) is { } own && IsOwnRow(own, target, block))
                block = own;
            else
                target = null;
            if (block == null || tool is MarkTool.Article or MarkTool.Erase)
                return null;

            if (target == null)
            {
                // Не выбран никто: колонка может быть нужна тому, у кого её ещё нет.
                var empty = block.Pairs.FindAll(p => Get(p, tool) == null);
                target = _marked.Find(empty.Contains) ?? (empty.Count == 1 ? empty[0] : null);
            }
            var owners = block.Pairs.FindAll(p => Get(p, tool) == column);
            return target == null || owners.Count == 0 || owners.Contains(target) ? null : (target, owners);
        }

        /// <summary>Даёт колонку ещё одному артикулу или сразу всем артикулам его строк; у прежних она остаётся.</summary>
        public void Share(ColumnPair target, MarkTool tool, int column, bool isForAll)
        {
            if (Layout.Blocks.Find(b => b.Pairs.Contains(target)) is not { } block)
                return;
            foreach (var article in isForAll ? block.Pairs.ConvertAll(p => p.Article) : [target.Article])
                SetRange(block, article, tool, column, isShared: true, isSwap: false);
            Finish(tool);
        }

        /// <summary>Забирает колонку себе, а прежнему артикулу отдаёт свою.</summary>
        public void Exchange(ColumnPair target, MarkTool tool, int column)
        {
            if (Layout.Blocks.Find(b => b.Pairs.Contains(target)) is not { } block)
                return;
            SetRange(block, target.Article, tool, column, isShared: true, isSwap: true);
            Finish(tool);
        }

        private void Finish(MarkTool tool)
        {
            Join();
            _filled.Add(tool);
            _hasValueClick = true;
        }

        /// <summary>Артикулы, у которых в этой строке одна и та же колонка.</summary>
        public List<int> ArticlesOf(MarkTool tool, int row, int column) =>
            [.. (BlockAt(row)?.Pairs ?? []).Where(p => Get(p, tool) == column).Select(p => p.Article).Order()];

        /// <summary>Чья это ячейка: артикул или его колонка; у общей колонки — первый, кроме <paramref name="except"/>.</summary>
        public ColumnPair? PairAt(int row, int column, ColumnPair? except) =>
            BlockAt(row)?.Pairs.Where(p => p.Article == column || IsValue(p, column)).OrderBy(p => p == except).FirstOrDefault();

        /// <summary>Артикул, выбранный щелчком в списке или в таблице.</summary>
        public ColumnPair? Selected => _selected is { } pair && Layout.Blocks.Exists(b => b.Pairs.Contains(pair)) ? pair : null;

        /// <summary>Относится ли ячейка к выбранному артикулу: сам артикул и его колонки во всём диапазоне.</summary>
        public bool IsSelected(int row, int column)
        {
            if (
                _selected is not { } selected
                || BlockAt(row)?.Pairs.Find(p => p.Article == selected.Article) is not { } pair
                || (pair.Article != column && !IsValue(pair, column))
            )
                return false;
            return Layout.Blocks.Find(b => b.Pairs.Contains(selected)) is { } block
                && RangeOf(block, selected.Article).Exists(b => b.Pairs.Contains(pair));
        }

        private int? Common(List<LayoutBlock> range, int article, MarkTool tool)
        {
            List<int> columns = [.. range.Select(b => Get(b.Pairs.Find(p => p.Article == article)!, tool)).OfType<int>()];
            if (_common.TryGetValue((article, tool), out var common) && columns.Contains(common))
                return common;
            return columns.Count == 0 ? null : columns[0];
        }

        /// <summary>Диапазон артикула стал длиннее: цена, количество и наличие тянутся за ним.</summary>
        private void TakeCommon(LayoutBlock block, ColumnPair pair)
        {
            foreach (var tool in Values)
                if (Common(RangeOf(block, pair.Article), pair.Article, tool) is { } column && CanHold(block, tool, column))
                    Set(pair, tool, column);
        }

        private static bool CanHold(LayoutBlock block, MarkTool tool, int? column) =>
            column is { } value && !block.Pairs.Exists(p => p.Article == value || (IsValue(p, value) && Get(p, tool) != value));

        /// <summary>Последняя строка, на которую действует отметка, сделанная в этой строке.</summary>
        private int EndOf(int row) => Layout.Blocks.Find(b => b.StartRow > row) is { } next ? next.StartRow - 1 : int.MaxValue;

        private List<LayoutBlock> BlocksIn(int first, int last)
        {
            var current = BlockAt(first);
            return Layout.Blocks.FindAll(b => b == current || (b.StartRow > first && b.StartRow <= last));
        }

        /// <summary>Границы блоков по краям диапазона: строки за ними должны читаться как прежде.</summary>
        private void Isolate(int first, int last)
        {
            if (last < int.MaxValue)
                Cut(last + 1);
            var source = BlockAt(first);
            if (Cut(first) is { } start && source != null)
                Follow(source, start);
        }

        private LayoutBlock? Cut(int row)
        {
            var block = BlockAt(row);
            if (block?.StartRow == row)
                return null;
            var next = Insert(row);
            if (block != null)
                next.Pairs.AddRange(Copy(block).Pairs);
            return next;
        }

        /// <summary>Убирает границы, по обе стороны которых теперь одно и то же.</summary>
        private void Join()
        {
            for (var i = Layout.Blocks.Count - 1; i >= 0; i--)
            {
                var block = Layout.Blocks[i];
                var previous = i == 0 ? null : Layout.Blocks[i - 1];
                // Выше первого блока строки и так не читаются.
                if (previous == null ? block.Pairs.Count > 0 : !HasSamePairs(previous, block))
                    continue;
                if (previous != null)
                    Follow(block, previous);
                Layout.Blocks.RemoveAt(i);
            }
        }

        /// <summary>Выбранное и отмеченное в одном блоке становится тем же в другом, с такими же парами.</summary>
        private void Follow(LayoutBlock from, LayoutBlock to)
        {
            if (_selected != null && from.Pairs.IndexOf(_selected) is >= 0 and var index)
                _selected = to.Pairs[index];
            for (var i = 0; i < _marked.Count; i++)
                if (from.Pairs.IndexOf(_marked[i]) is >= 0 and var position)
                    _marked[i] = to.Pairs[position];
        }

        private static bool HasSamePairs(LayoutBlock first, LayoutBlock second) =>
            first.Pairs.Select(Columns).SequenceEqual(second.Pairs.Select(Columns));

        private static (int, int?, int?, int?) Columns(ColumnPair pair) =>
            (pair.Article, pair.Price, pair.Quantity, pair.Availability);

        /// <summary>Чем программа считает ячейку; <c>null</c> — не использует.</summary>
        public MarkTool? RoleAt(int row, int column)
        {
            foreach (var pair in BlockAt(row)?.Pairs ?? [])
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

        private void AddArticle(LayoutBlock block, int row, int column)
        {
            _selected = null;
            ClearValue(block, column);
            var pair = new ColumnPair { Article = column };
            block.Pairs.Add(pair);
            TakeCommon(block, pair);
            MarkArticle(pair, row);
        }

        /// <summary>
        /// Товар без такой колонки, если пользователь не показал, чью он отмечает: сначала среди артикулов, стоящих
        /// подряд перед ней, — первая цена первому, вторая второму, — потом любой.
        /// </summary>
        private static ColumnPair? FindUnfilled(LayoutBlock block, ColumnPair nearest, MarkTool tool)
        {
            List<ColumnPair> ordered = [.. block.Pairs.OrderBy(p => p.Article)];
            var first = ordered.IndexOf(nearest);
            var last = first;
            while (first > 0 && ordered[first - 1].Article == ordered[first].Article - 1)
                first--;
            return ordered[first..(last + 1)].Find(p => Get(p, tool) == null) ?? ordered.Find(p => Get(p, tool) == null);
        }

        /// <summary>К какому товару отнести отмеченную колонку.</summary>
        private ColumnPair FindPair(LayoutBlock block, MarkTool tool, int row, int column)
        {
            var nearest = block.Pairs.OrderBy(p => p.Article).LastOrDefault(p => p.Article < column) ?? block.Pairs[0];
            var marked = _marked.FindAll(block.Pairs.Contains);
            if (marked.Count == 1 && Get(marked[0], tool) == null)
                return marked[0];
            // Раньше колонка доставалась ближайшему слева и стирала уже указанную, хотя у соседнего артикула её не было.
            if (marked.Count <= 1)
                return FindUnfilled(block, nearest, tool)
                    ?? (marked.Count == 1 && row == _markedRow ? marked[0] : nearest);

            // Отметили несколько артикулов подряд: колонка между ними — того, что слева, а остальные идут по порядку —
            // первая цена первому артикулу, вторая второму.
            var isBetween = nearest.Article < column && marked.Contains(nearest) && marked.Exists(p => p.Article > column);
            if (isBetween && Get(nearest, tool) == null)
                return nearest;
            return marked.Find(p => Get(p, tool) == null) ?? FindUnfilled(block, nearest, tool) ?? nearest;
        }

        private static bool IsValue(ColumnPair pair, int column) =>
            pair.Price == column || pair.Quantity == column || pair.Availability == column;

        private static void ClearValue(LayoutBlock block, int column, MarkTool? except = null)
        {
            foreach (var pair in block.Pairs)
                foreach (var tool in Values)
                    if (tool != except && Get(pair, tool) == column)
                        Set(pair, tool, null);
        }

        public static int? Get(ColumnPair pair, MarkTool tool) =>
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
