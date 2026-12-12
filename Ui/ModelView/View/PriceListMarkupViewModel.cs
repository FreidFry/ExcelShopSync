using Business.Services.PriceLists;
using Core.Entity;
using Core.Enums;
using Core.Interfaces.Common;
using OfficeOpenXml;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Ui.ModelView.Base;
using Ui.ModelView.Models.PriceLists;

namespace Ui.ModelView.View
{
    /// <summary>Разметка прайс-листа в окне сведений о файле.</summary>
    public partial class PriceListMarkupViewModel : ViewModelBase
    {
        private const string Resource = "FileDetailsWindow";
        private const string ShopResource = "ShopManagerWindow";

        private readonly FileDetails _details;
        private readonly PriceListLayouts _layouts;
        private readonly KnownArticles _knownArticles;
        private readonly IDialogService _dialogs;
        private readonly IQuestionDialog _questions;
        private readonly ILocalizationService _localization;
        private readonly Dictionary<string, SheetMarkup> _sheets;

        private Guid _id = Guid.NewGuid();
        private string? _selected;

        private readonly Stack<Snapshot> _undo = new();
        private int _saves;
        private Anchor? _anchor;

        // Артикул, для которого нажали «поменяться»: ждём, с каким.
        private ColumnPair? _swap;

        // Протягивание с Ctrl или Alt, пока кнопка не отпущена.
        private RowRange? _range;
        private int _rangeStart;
        private bool _isErasing;
        private bool _isRowsOnly;

        public PriceListMarkupViewModel(
            FileDetails details,
            PriceListLayouts layouts,
            KnownArticles knownArticles,
            IDialogService dialogs,
            IQuestionDialog questions,
            ILocalizationService localization
        )
        {
            _details = details;
            _layouts = layouts;
            _knownArticles = knownArticles;
            _dialogs = dialogs;
            _questions = questions;
            _localization = localization;

            var saved = details.PriceList;
            // Не подошедшую разметку не заменяем: она может быть от другого прайс-листа с таким же именем.
            if (saved is { NeedsCheck: false })
                _id = saved.Layout.Id;
            NeedsCheck = saved is { NeedsCheck: true };
            HasSaved = saved != null;
            _sheets = details.Sheets.ToDictionary(
                s => s.Name,
                s => new SheetMarkup(s.Name, saved?.Layout.Sheets.Find(l => l.Sheet == s.Name)?.Blocks ?? [])
            );

            Tools =
            [
                new(MarkTool.Article, localization.GetString(ShopResource, "Article")),
                new(MarkTool.Price, localization.GetString(ShopResource, "Price")),
                new(MarkTool.Quantity, localization.GetString(ShopResource, "Quantity")),
                new(MarkTool.Availability, localization.GetString(ShopResource, "Availability")),
                new(MarkTool.Erase, L("MarkErase")),
            ];
            SelectedTool = Tools[0];
            Status = NeedsCheck ? L("MarkNeedsCheck") : string.Empty;
        }

        private ColumnPair? Target => SelectedTool is { } option ? Current?.GetTarget(option.Tool) : null;

        /// <summary>Изменилось то, чем программа считает ячейки: их пора перекрасить.</summary>
        public event Action? MarksChanged;

        /// <summary>В списке выбран диапазон: эти строки должны быть видны в таблице.</summary>
        public event Action<int, int>? RowsRequested;

        public IReadOnlyList<MarkToolOption> Tools { get; }

        public MarkToolOption? SelectedTool
        {
            get;
            set
            {
                if (field == value)
                    return;
                this.RaiseAndSetIfChanged(ref field, value);
                (_anchor, _swap) = (null, null);
                // От инструмента зависит, чей будет следующий щелчок.
                ShowHint();
                Refresh();
            }
        }

        [Reactive]
        public partial IReadOnlyList<BlockLine> Blocks { get; private set; } = [];

        [Reactive]
        public partial string Status { get; private set; }

        /// <summary>Что спросить над таблицей; <c>null</c> — ничего.</summary>
        [Reactive]
        public partial ShareQuestion? Question { get; private set; }

        [Reactive]
        public partial bool NeedsCheck { get; private set; }

        [Reactive]
        public partial bool HasSaved { get; private set; }

        [Reactive]
        public partial bool IsDirty { get; private set; }

        [Reactive]
        public partial bool IsSearching { get; private set; }

        public bool CanSave => IsDirty || NeedsCheck;

        /// <summary>На листе есть артикулы без цены, количества и наличия.</summary>
        public bool HasUnfinished => Current?.HasProblems == true;

        /// <summary>Есть что сбросить: сохранённая разметка или отметки, которые ещё не сохранили.</summary>
        public bool CanClear => HasSaved || _sheets.Values.Any(s => s.Layout.Blocks.Count > 0);

        private SheetMarkup? Current => _selected == null ? null : _sheets.GetValueOrDefault(_selected);

        public bool IsMarked(string sheet) => _sheets.TryGetValue(sheet, out var markup) && markup.Layout.Blocks.Count > 0;

        public void SelectSheet(string? sheet)
        {
            _selected = sheet;
            (_anchor, _range, _swap) = (null, null, null);
            Refresh();
        }

        /// <summary>Ячейка выбранного артикула или его колонок.</summary>
        public bool IsSelected(int row, int column) => Current?.IsSelected(row, column) == true;

        public MarkTool? RoleAt(int row, int column) => Current?.RoleAt(row, column);

        /// <summary>Строки, которые отметит протягивание, если отпустить кнопку сейчас.</summary>
        public bool IsInRange(int row, int column) =>
            _range is { } range && range.Column == column && range.First <= row && row <= range.Last;

        public void Click(int row, int column)
        {
            if (Current is not { } markup || SelectedTool is not { } option)
                return;
            if (TrySwapAt(markup, row, column))
                return;

            var cell = Locate(markup, row, column);
            Question = null;
            if (markup.FindShared(option.Tool, cell.First, cell.Column) is { } shared)
            {
                _anchor = null;
                Question = new ShareQuestion(
                    string.Format(
                        L("MarkShareQuestion"),
                        option.Text,
                        Letter(cell.Column),
                        Letters(shared.Owners.Select(p => p.Article)),
                        Letter(shared.Target.Article)
                    ),
                    shared.Target,
                    option.Tool,
                    cell.Column,
                    CanSwap: SheetMarkup.Get(shared.Target, option.Tool) != null,
                    CanShareAll: markup.Layout.Blocks.Find(b => b.Pairs.Contains(shared.Target))!.Pairs.Count > 2
                );
                return;
            }

            var before = TakeSnapshot();
            if (!markup.Click(option.Tool, cell.First, cell.Column))
            {
                _anchor = null;
                Status = L(FailText(option.Tool));
                return;
            }
            _anchor = new Anchor(cell.First, null, cell.Column, before.Sheets[markup.Layout.Sheet]);
            Changed(before);
        }

        /// <summary>Shift: в той же колонке — строки от прошлого щелчка до этой, в другой — все колонки между ними.</summary>
        public void ClickTo(int row, int column)
        {
            if (Current is not { } markup || SelectedTool is not { } option)
                return;
            if (TrySwapAt(markup, row, column))
                return;
            if (_anchor is not { } anchor)
            {
                Click(row, column);
                return;
            }

            column = Locate(anchor.Before, row, column).Column;
            if (column == anchor.Column)
                MarkRows(option.Tool, anchor.Before, anchor.First, row, column, anchor);
            else
                MarkColumns(option.Tool, anchor, column);
        }

        /// <summary>Щелчок по заголовку: колонка целиком, во всех блоках листа.</summary>
        public void ClickHeader(int column, bool isShift)
        {
            if (Current is not { } markup || SelectedTool is not { } option)
                return;
            _swap = null;
            if (isShift && _anchor is { } anchor && anchor.Column != column)
            {
                MarkColumns(option.Tool, anchor, column);
                return;
            }

            var before = TakeSnapshot();
            var first = markup.Layout.Blocks.Count == 0 ? 1 : markup.Layout.Blocks[0].StartRow;
            // Строки между диапазонами пропущены нарочно: новый артикул этого не отменяет.
            var keepSkipped = markup.Layout.Blocks.Count > 0;
            if (!markup.MarkRows(option.Tool, first, int.MaxValue, column, keepSkipped))
            {
                _anchor = null;
                Status = L(FailText(option.Tool));
                return;
            }
            _anchor = new Anchor(first, int.MaxValue, column, before.Sheets[markup.Layout.Sheet], keepSkipped);
            Changed(before);
        }

        /// <summary>Начало диапазона строк. Отмечает его <see cref="FinishRange"/>, до этого он только показан.</summary>
        /// <param name="isErasing">Alt: не отметить, а снять отметку.</param>
        /// <param name="isRowsOnly"><c>false</c> — щелчок без протягивания относится ко всему диапазону артикула.</param>
        public void StartRange(int row, int column, bool isErasing = false, bool isRowsOnly = true)
        {
            if (Current is not { } markup)
                return;
            if (TrySwapAt(markup, row, column))
                return;
            _rangeStart = row;
            (_isErasing, _isRowsOnly) = (isErasing, isRowsOnly);
            _range = Locate(markup, row, column);
            MarksChanged?.Invoke();
        }

        public void MoveRange(int row)
        {
            if (_range is not { } range || Current is not { } markup)
                return;
            // Потянули — значит, нужны только эти строки, даже если указатель вернулся к первой.
            _isRowsOnly |= row != _rangeStart;
            var next = Span(markup, _rangeStart, row, range.Column);
            if (next == range)
                return;
            _range = next;
            MarksChanged?.Invoke();
        }

        public void FinishRange()
        {
            if (_range is not { } range || Current is not { } markup || SelectedTool is not { } option)
                return;
            _range = null;
            if (_isErasing)
                EraseRows(markup, range);
            else
                MarkRows(option.Tool, markup, range.First, range.Last, range.Column, null);
            MarksChanged?.Invoke();
        }

        private void EraseRows(SheetMarkup markup, RowRange range)
        {
            var before = TakeSnapshot();
            var isErased = _isRowsOnly
                ? markup.EraseRows(range.First, LastOf(range), range.Column)
                : markup.Erase(_rangeStart, range.Column);
            _anchor = null;
            if (!isErased)
            {
                Status = L("MarkNothing");
                return;
            }
            Changed(before);
        }

        /// <summary>Протянули до конца — значит, «и всё, что ниже»: в следующем прайс-листе строк может быть больше.</summary>
        private int LastOf(RowRange range) =>
            range.Last > range.First && range.Last >= (Sheet?.Cells.Count ?? 0) ? int.MaxValue : range.Last;

        public void CancelRange()
        {
            if (_range == null)
                return;
            _range = null;
            MarksChanged?.Invoke();
        }

        public void Undo()
        {
            if (_range != null || !_undo.TryPop(out var step))
                return;
            var changed = _sheets.Where(s => !s.Value.IsSame(step.Sheets[s.Key])).Select(s => s.Key.Trim()).ToList();
            foreach (var (name, markup) in step.Sheets)
                _sheets[name] = markup;
            (_anchor, _swap) = (null, null);
            // После сохранения прежняя разметка — уже не та, что в файле.
            IsDirty = step.IsDirty || step.Saves != _saves;
            Status = string.Format(L("MarkUndone"), string.Join(", ", changed));
            Refresh();
        }

        /// <param name="source">Разметка, к которой добавляется отметка: при Shift — та, что была до первого щелчка.</param>
        /// <param name="anchor">Откуда считать следующий Shift; <c>null</c> — от этого диапазона.</param>
        private void MarkRows(MarkTool tool, SheetMarkup source, int from, int to, int column, Anchor? anchor)
        {
            var before = TakeSnapshot();
            var markup = source.Clone();
            var range = Span(markup, from, to, column);
            var last = LastOf(range);
            if (!markup.MarkRows(tool, range.First, last, column))
            {
                _anchor = null;
                Status = L(FailText(tool));
                return;
            }
            _sheets[markup.Layout.Sheet] = markup;
            _anchor = anchor ?? new Anchor(range.First, last, column, before.Sheets[markup.Layout.Sheet]);
            Changed(before);
            ShowShared(tool, range.First, column);
        }

        private void MarkColumns(MarkTool tool, Anchor anchor, int column)
        {
            var before = TakeSnapshot();
            var markup = anchor.Before.Clone();
            var last = anchor.Last ?? markup.Layout.Blocks.Find(b => b.StartRow > anchor.First)?.StartRow - 1 ?? int.MaxValue;
            var (left, right) = (Math.Min(anchor.Column, column), Math.Max(anchor.Column, column));
            var columns = Enumerable
                .Range(left, right - left + 1)
                .Where(c => c == anchor.Column || tool == MarkTool.Erase || HasValues(c, anchor.First, last));
            var extra = markup.MarkColumns(tool, anchor.First, anchor.Last, columns, anchor.Column, anchor.KeepSkipped);
            if (extra == null)
            {
                Status = L("MarkNoArticle");
                return;
            }
            _sheets[markup.Layout.Sheet] = markup;
            Changed(before);
            if (extra.Count > 0)
                Status = string.Format(L("MarkExtra"), string.Join(", ", extra.Select(ExcelCellAddress.GetColumnLetter)));
        }

        private static string FailText(MarkTool tool) => tool == MarkTool.Erase ? "MarkNothing" : "MarkNoArticle";

        /// <summary>Есть ли в колонке что отмечать; у широкого объединения — только в первой его колонке.</summary>
        private bool HasValues(int column, int first, int last)
        {
            if (Sheet is not { } sheet)
                return false;
            for (var row = first; row <= Math.Min(last, sheet.Cells.Count); row++)
                if (
                    column <= sheet.Cells[row - 1].Count
                    && sheet.Cells[row - 1][column - 1].Length > 0
                    && (!sheet.Merges.TryGetValue(new (row, column), out var merge) || merge.First.Column == column)
                )
                    return true;
            return false;
        }

        private RowRange Locate(SheetMarkup markup, int row, int column)
        {
            if (Sheet?.Merges.TryGetValue(new (row, column), out var merge) != true)
                return new RowRange(row, row, column);
            // На экране объединение — одна ячейка, и значение у него одно, в первой. Но выше начала блока не поднимаемся:
            // цена бывает общей и с товарами предыдущего блока.
            var blockStart = markup.Layout.Blocks.LastOrDefault(b => b.StartRow <= row)?.StartRow ?? 1;
            return new RowRange(Math.Max(merge.First.Row, blockStart), merge.Last.Row, merge.First.Column);
        }

        private RowRange Span(SheetMarkup markup, int from, int to, int column)
        {
            var (start, end) = (Locate(markup, from, column), Locate(markup, to, column));
            return new RowRange(Math.Min(start.First, end.First), Math.Max(start.Last, end.Last), column);
        }

        [ReactiveCommand]
        private void SelectPair(PairLine? line)
        {
            if (line == null || Current is not { } markup)
                return;
            if (_swap != null)
            {
                FinishSwap(line.Pair);
                return;
            }
            _anchor = null;
            markup.Select(line.Pair);
            if (SelectedTool is not { Tool: MarkTool.Price or MarkTool.Quantity or MarkTool.Availability })
                SelectedTool = Tools[1];
            ShowHint();
            Refresh();
            var blocks = markup.Layout.Blocks;
            var index = blocks.FindIndex(b => b.Pairs.Contains(line.Pair));
            if (index >= 0)
                RowsRequested?.Invoke(blocks[index].StartRow, index + 1 < blocks.Count ? blocks[index + 1].StartRow - 1 : int.MaxValue);
        }

        [ReactiveCommand]
        private void Share() => Answer((markup, q) => markup.Share(q.Target, q.Tool, q.Column, isForAll: false));

        [ReactiveCommand]
        private void ShareAll() => Answer((markup, q) => markup.Share(q.Target, q.Tool, q.Column, isForAll: true));

        [ReactiveCommand]
        private void Exchange() => Answer((markup, q) => markup.Exchange(q.Target, q.Tool, q.Column));

        [ReactiveCommand]
        private void CancelShare() => Question = null;

        private void Answer(Action<SheetMarkup, ShareQuestion> apply)
        {
            if (Question is not { } question || Current is not { } markup)
                return;
            var row = markup.Layout.Blocks.Find(b => b.Pairs.Contains(question.Target))?.StartRow ?? 1;
            var before = TakeSnapshot();
            apply(markup, question);
            Changed(before);
            ShowShared(question.Tool, row, question.Column);
        }

        /// <summary>Сообщает, что колонка теперь общая: при отметке с Ctrl об этом не спрашивают.</summary>
        private void ShowShared(MarkTool tool, int row, int column)
        {
            if (Current?.ArticlesOf(tool, row, column) is { Count: > 1 } articles && tool is not (MarkTool.Article or MarkTool.Erase))
                Status = string.Format(L("MarkSharedNow"), Label(tool), Letter(column), Letters(articles));
        }

        /// <summary>Начинает обмен колонками: с каким артикулом, покажет следующий щелчок в списке или в таблице.</summary>
        [ReactiveCommand]
        private void StartSwap(PairLine? line)
        {
            if (line == null || Current is not { } markup)
                return;
            if (_swap == line.Pair)
            {
                CancelSwap();
                return;
            }
            if (_swap != null)
            {
                FinishSwap(line.Pair);
                return;
            }
            _anchor = null;
            _swap = line.Pair;
            markup.Select(line.Pair);
            Status = string.Format(L("MarkSwapHint"), ExcelCellAddress.GetColumnLetter(line.Pair.Article));
            Refresh();
        }

        /// <summary>Esc: отменяет обмен или закрывает вопрос об общей колонке.</summary>
        /// <returns><c>false</c> — отменять нечего.</returns>
        public bool CancelSwap()
        {
            if (_swap == null && Question == null)
                return false;
            _swap = null;
            ShowHint();
            Refresh();
            return true;
        }

        /// <returns><c>true</c>, если щелчок выбирал, с кем поменяться, и отмечать ничего не нужно.</returns>
        private bool TrySwapAt(SheetMarkup markup, int row, int column)
        {
            if (_swap == null)
                return false;
            var cell = Locate(markup, row, column);
            // Мимо артикулов — ждём следующего щелчка.
            if (markup.PairAt(cell.First, cell.Column, except: _swap) is { } other)
                FinishSwap(other);
            return true;
        }

        private void FinishSwap(ColumnPair other)
        {
            if (_swap is not { } pair || Current is not { } markup)
                return;
            if (pair == other)
            {
                CancelSwap();
                return;
            }
            var before = TakeSnapshot();
            _swap = null;
            var isSwapped = markup.Swap(pair, other);
            Changed(before);
            if (!isSwapped)
                Status = L("MarkSwapFailed");
        }

        [ReactiveCommand]
        private void RemovePair(PairLine? line)
        {
            if (line == null)
                return;
            var before = TakeSnapshot();
            (_anchor, _swap) = (null, null);
            Current?.Remove(line.Pair);
            Changed(before);
        }

        [ReactiveCommand]
        private void RemoveBlock(BlockLine? line)
        {
            if (line == null)
                return;
            var before = TakeSnapshot();
            (_anchor, _swap) = (null, null);
            Current?.Remove(line.Block);
            Changed(before);
        }

        [ReactiveCommand]
        private async Task SuggestAsync()
        {
            IsSearching = true;
            try
            {
                var found = await Task.Run(() =>
                {
                    var articles = _knownArticles.Load();
                    return _details.Sheets.Select(s => LayoutSuggester.Suggest(s.ToGrid(), articles)).ToList();
                });

                var before = TakeSnapshot();
                (_anchor, _swap) = (null, null);
                var isFound = false;
                foreach (var layout in found)
                {
                    // Размеченное вручную на других листах не трогаем.
                    if (layout.Blocks.Count == 0 || (layout.Sheet != _selected && IsMarked(layout.Sheet)))
                        continue;
                    _sheets[layout.Sheet] = new SheetMarkup(layout.Sheet, layout.Blocks);
                    isFound = true;
                }
                if (isFound)
                    Changed(before);
                Status = L(isFound ? "MarkFound" : "MarkNotFound");
            }
            finally
            {
                IsSearching = false;
            }
        }

        [ReactiveCommand]
        public Task SaveAsync() => TrySaveAsync();

        /// <returns><c>false</c> — не сохранено: готовых артикулов нет или пользователь решил доделать.</returns>
        private async Task<bool> TrySaveAsync()
        {
            if (!CanSave)
                return true;
            var unfinished = _sheets.Values.Where(s => s.HasProblems).Select(s => s.Layout.Sheet.Trim()).ToList();
            var layout = new PriceListLayout
            {
                Id = _id,
                Sheets =
                [
                    .. _sheets
                        .Values.Where(s => s.Layout.Blocks.Count > 0)
                        .Select(s => s.HasProblems ? s.GetFinished() : new SheetMarkup(s.Layout.Sheet, s.Layout.Blocks).Layout)
                        .OfType<SheetLayout>(),
                ],
            };
            if (unfinished.Count > 0)
            {
                var sheets = string.Join(", ", unfinished);
                if (layout.Sheets.Count == 0)
                {
                    Status = string.Format(L("MarkNothingToSave"), sheets);
                    return false;
                }
                var question = string.Format(L("MarkSavePartly"), sheets);
                if (!await _dialogs.QuestionDialogAsync(L("MarkUnsavedTitle"), question, MyIcon.Warning))
                    return false;
            }
            var grids = _details.Sheets.Select(s => s.ToGrid()).ToList();
            if (layout.Sheets.Count == 0)
                _layouts.Remove(_id);
            else
                await Task.Run(() => _layouts.Save(_details.FileName, layout, grids));

            NeedsCheck = false;
            HasSaved = layout.Sheets.Count > 0;
            IsDirty = false;
            _saves++;
            Status = L("MarkSaved");
            Refresh();
            return true;
        }

        [ReactiveCommand]
        public async Task ClearAsync()
        {
            var sheet = Current is { Layout.Blocks.Count: > 0 } current ? current.Layout.Sheet : null;
            var marked = _sheets.Values.Where(s => s.Layout.Blocks.Count > 0).Select(s => s.Layout.Sheet.Trim()).DefaultIfEmpty("—");
            List<string> options = [string.Format(L("MarkClearFile"), _details.FileName)];
            // На неразмеченном листе сбрасывать нечего: остаётся весь файл.
            if (sheet != null)
                options.Insert(0, string.Format(L("MarkClearSheet"), sheet.Trim()));
            var text = string.Format(L("MarkClearQuestion"), string.Join(", ", marked));
            // Окно вопроса показывают из фонового потока.
            if (await Task.Run(() => _questions.AskAsync(L("MarkClearTitle"), text, options, canApplyToAll: false)) is not { } answer)
                return;

            _undo.Push(TakeSnapshot());
            _saves++;
            (_anchor, _swap) = (null, null);
            Guid[] ids = _details.PriceList is { } saved ? [_id, saved.Layout.Id] : [_id];
            if (sheet != null && answer.Option == 0)
            {
                HasSaved = ids.Distinct().ToList().ConvertAll(id => _layouts.RemoveSheet(id, sheet)).Contains(true);
                _sheets[sheet] = new SheetMarkup(sheet, []);
                Status = string.Format(L("MarkSheetCleared"), sheet.Trim());
            }
            else
            {
                foreach (var id in ids)
                    _layouts.Remove(id);
                HasSaved = false;
                foreach (var name in _sheets.Keys.ToList())
                    _sheets[name] = new SheetMarkup(name, []);
                Status = L("MarkFileCleared");
            }
            // Несохранённое на других листах остаётся несохранённым.
            IsDirty &= _sheets.Values.Any(s => s.Layout.Blocks.Count > 0);
            NeedsCheck &= HasSaved;
            Refresh();
        }

        /// <summary>Перед закрытием окна: предлагает сохранить разметку.</summary>
        /// <returns><c>false</c> — окно закрывать рано.</returns>
        public async Task<bool> ConfirmCloseAsync()
        {
            if (!IsDirty)
                return true;
            if (_sheets.Values.All(s => s.GetFinished() == null) && _sheets.Values.Any(s => s.HasProblems))
                return await _dialogs.QuestionDialogAsync(L("MarkUnsavedTitle"), L("MarkUnfinished"), MyIcon.Warning);
            if (!await _dialogs.QuestionDialogAsync(L("MarkUnsavedTitle"), L("MarkUnsaved"), MyIcon.Question))
                return true;
            try
            {
                return await TrySaveAsync();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Закрытие окна — не команда: общий обработчик ошибок его не видит.
                await _dialogs.ShowDefaultDialogAsync(L("MarkUnsavedTitle"), ex.Message, MyIcon.Error);
                return false;
            }
        }

        private SheetDetails? Sheet => _details.Sheets.FirstOrDefault(s => s.Name == _selected);

        private void Changed(Snapshot before)
        {
            // Щелчок, который только выбрал артикул, отменять нечего.
            if (_sheets.Any(s => !s.Value.IsSame(before.Sheets[s.Key])))
            {
                _undo.Push(before);
                IsDirty = true;
            }
            ShowHint();
            Refresh();
        }

        private Snapshot TakeSnapshot() => new(_sheets.ToDictionary(s => s.Key, s => s.Value.Clone()), IsDirty, _saves);

        private void ShowHint() =>
            Status =
                Target is { } pair
                    ? string.Format(L("MarkSelected"), ExcelCellAddress.GetColumnLetter(pair.Article))
                    : NeedsCheck ? L("MarkNeedsCheck") : string.Empty;

        private void Refresh()
        {
            // Вопрос был о прежней разметке.
            Question = null;
            var blocks = Current?.Layout.Blocks ?? [];
            // Показываем только то, что читается: пустой блок лишь заканчивает предыдущий диапазон.
            Blocks =
            [
                .. blocks
                    .Select((block, i) => (Block: block, Last: i + 1 < blocks.Count ? blocks[i + 1].StartRow - 1 : (int?)null))
                    .Where(b => b.Block.Pairs.Count > 0)
                    .Select(b => Describe(b.Block, b.Last)),
            ];
            this.RaisePropertyChanged(nameof(CanSave));
            this.RaisePropertyChanged(nameof(CanClear));
            this.RaisePropertyChanged(nameof(HasUnfinished));
            MarksChanged?.Invoke();
        }

        private BlockLine Describe(LayoutBlock block, int? lastRow)
        {
            var rows =
                lastRow == null ? string.Format(L("MarkRowsToEnd"), block.StartRow)
                : lastRow == block.StartRow ? string.Format(L("MarkRow"), lastRow)
                : string.Format(L("MarkRows"), block.StartRow, lastRow);
            // Меняться можно и с другим диапазоном.
            var isSwappable = Current!.Layout.Blocks.Sum(b => b.Pairs.Count) > 1;
            return new BlockLine(
                block,
                rows,
                [
                    .. block.Pairs.Select(p => new PairLine(
                        p,
                        $"{Label(MarkTool.Article)} {Letter(p.Article)}",
                        [.. DescribeValues(block, p)],
                        p == Current.Selected,
                        isSwappable,
                        p == _swap
                    )),
                ]
            );
        }

        private IEnumerable<ValueBadge> DescribeValues(LayoutBlock block, ColumnPair pair)
        {
            foreach (var tool in (MarkTool[])[MarkTool.Price, MarkTool.Quantity, MarkTool.Availability])
                if (SheetMarkup.Get(pair, tool) is { } column)
                {
                    var owners = block.Pairs.FindAll(p => SheetMarkup.Get(p, tool) == column);
                    yield return new ValueBadge(
                        tool,
                        $"{Label(tool)} {Letter(column)}",
                        owners.Count > 1 ? string.Format(L("MarkSharedBy"), Letters(owners.Select(p => p.Article))) : null
                    );
                }
        }

        private static string Letter(int column) => ExcelCellAddress.GetColumnLetter(column);

        private static string Letters(IEnumerable<int> columns) => string.Join(", ", columns.Order().Select(Letter));

        private string Label(MarkTool tool) => Tools.First(t => t.Tool == tool).Text;

        private string L(string key) => _localization.GetString(Resource, key);

        private readonly record struct RowRange(int First, int Last, int Column);

        /// <summary>Отметка, от которой Shift считает диапазон.</summary>
        /// <param name="Last"><c>null</c> — обычный щелчок: до следующего блока.</param>
        /// <param name="Before">Разметка до этой отметки: каждый следующий Shift заменяет предыдущий.</param>
        private sealed record Anchor(int First, int? Last, int Column, SheetMarkup Before, bool KeepSkipped = false);

        private sealed record Snapshot(Dictionary<string, SheetMarkup> Sheets, bool IsDirty, int Saves);
    }
}
