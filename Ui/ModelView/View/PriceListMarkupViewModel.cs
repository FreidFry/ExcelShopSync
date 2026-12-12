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
        private readonly ILocalizationService _localization;
        private readonly Dictionary<string, SheetMarkup> _sheets;

        private Guid _id = Guid.NewGuid();
        private string? _selected;

        public PriceListMarkupViewModel(
            FileDetails details,
            PriceListLayouts layouts,
            KnownArticles knownArticles,
            IDialogService dialogs,
            ILocalizationService localization
        )
        {
            _details = details;
            _layouts = layouts;
            _knownArticles = knownArticles;
            _dialogs = dialogs;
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
                new(MarkTool.Stop, L("MarkStop")),
            ];
            SelectedTool = Tools[0];
            Status = NeedsCheck ? L("MarkNeedsCheck") : L("MarkHint");
        }

        /// <summary>Изменилось то, чем программа считает ячейки: их пора перекрасить.</summary>
        public event Action? MarksChanged;

        public IReadOnlyList<MarkToolOption> Tools { get; }

        [Reactive]
        public partial MarkToolOption? SelectedTool { get; set; }

        [Reactive]
        public partial IReadOnlyList<BlockLine> Blocks { get; private set; } = [];

        [Reactive]
        public partial string Status { get; private set; }

        [Reactive]
        public partial bool NeedsCheck { get; private set; }

        [Reactive]
        public partial bool HasSaved { get; private set; }

        [Reactive]
        public partial bool IsDirty { get; private set; }

        [Reactive]
        public partial bool IsSearching { get; private set; }

        public bool CanSave => (IsDirty || NeedsCheck) && !_sheets.Values.Any(s => s.HasProblems);

        private SheetMarkup? Current => _selected == null ? null : _sheets.GetValueOrDefault(_selected);

        public bool IsMarked(string sheet) => _sheets.TryGetValue(sheet, out var markup) && markup.Layout.Blocks.Count > 0;

        public void SelectSheet(string? sheet)
        {
            _selected = sheet;
            Refresh();
        }

        public MarkTool? RoleAt(int row, int column) => Current?.RoleAt(row, column);

        public void Click(int row, int column)
        {
            if (Current is not { } markup || SelectedTool is not { } option)
                return;

            if (Sheet?.Merges.TryGetValue(new (row, column), out var merge) == true)
            {
                // На экране объединение — одна ячейка, и значение у него одно, в первой. Но выше начала блока не поднимаемся:
                // цена бывает общей и с товарами предыдущего блока.
                var blockStart = markup.Layout.Blocks.LastOrDefault(b => b.StartRow <= row)?.StartRow ?? 1;
                (row, column) = (Math.Max(merge.First.Row, blockStart), merge.First.Column);
            }
            if (!markup.Click(option.Tool, row, column))
            {
                Status = L("MarkNoArticle");
                return;
            }

            // Обычно артикулы и цены отмечают парами.
            if (option.Tool is MarkTool.Article or MarkTool.Price && markup.RoleAt(row, column) == option.Tool)
                SelectedTool = Tools[option.Tool == MarkTool.Article ? 1 : 0];
            Changed();
        }

        [ReactiveCommand]
        private void RemoveBlock(BlockLine? line)
        {
            if (line == null)
                return;
            Current?.Remove(line.Block);
            Changed();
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
                    Changed();
                Status = L(isFound ? "MarkFound" : "MarkNotFound");
            }
            finally
            {
                IsSearching = false;
            }
        }

        [ReactiveCommand]
        public async Task SaveAsync()
        {
            if (!CanSave)
                return;
            var layout = new PriceListLayout
            {
                Id = _id,
                Sheets = [.. _sheets.Values.Select(s => s.Layout).Where(l => l.Blocks.Count > 0)],
            };
            var grids = _details.Sheets.Select(s => s.ToGrid()).ToList();
            if (layout.Sheets.Count == 0)
                _layouts.Remove(_id);
            else
                await Task.Run(() => _layouts.Save(_details.FileName, layout, grids));

            // Дальнейшие правки в этом же окне не должны менять объект, отданный в хранилище.
            foreach (var sheet in layout.Sheets)
                _sheets[sheet.Sheet] = new SheetMarkup(sheet.Sheet, sheet.Blocks);
            NeedsCheck = false;
            HasSaved = layout.Sheets.Count > 0;
            IsDirty = false;
            Status = L("MarkSaved");
            Refresh();
        }

        [ReactiveCommand]
        private async Task ClearAsync()
        {
            if (!await _dialogs.QuestionDialogAsync(L("MarkClear"), L("MarkClearQuestion"), MyIcon.Question))
                return;
            _layouts.Remove(_id);
            if (_details.PriceList is { } saved)
                _layouts.Remove(saved.Layout.Id);
            foreach (var sheet in _sheets.Keys.ToList())
                _sheets[sheet] = new SheetMarkup(sheet, []);
            NeedsCheck = false;
            HasSaved = false;
            IsDirty = false;
            Status = L("MarkHint");
            Refresh();
        }

        /// <summary>Перед закрытием окна: предлагает сохранить разметку.</summary>
        /// <returns><c>false</c> — окно закрывать рано.</returns>
        public async Task<bool> ConfirmCloseAsync()
        {
            if (!IsDirty)
                return true;
            if (!CanSave)
                return await _dialogs.QuestionDialogAsync(L("MarkUnsavedTitle"), L("MarkUnfinished"), MyIcon.Warning);
            if (!await _dialogs.QuestionDialogAsync(L("MarkUnsavedTitle"), L("MarkUnsaved"), MyIcon.Question))
                return true;
            try
            {
                await SaveAsync();
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Закрытие окна — не команда: общий обработчик ошибок его не видит.
                await _dialogs.ShowDefaultDialogAsync(L("MarkUnsavedTitle"), ex.Message, MyIcon.Error);
                return false;
            }
        }

        private SheetDetails? Sheet => _details.Sheets.FirstOrDefault(s => s.Name == _selected);

        private void Changed()
        {
            IsDirty = true;
            Status = L(NeedsCheck ? "MarkNeedsCheck" : "MarkHint");
            Refresh();
        }

        private void Refresh()
        {
            var blocks = Current?.Layout.Blocks ?? [];
            Blocks = [.. blocks.Select((block, i) => Describe(block, i + 1 < blocks.Count ? blocks[i + 1].StartRow - 1 : null))];
            this.RaisePropertyChanged(nameof(CanSave));
            MarksChanged?.Invoke();
        }

        private BlockLine Describe(LayoutBlock block, int? lastRow)
        {
            var rows =
                lastRow == null
                    ? string.Format(L("MarkRowsToEnd"), block.StartRow)
                    : string.Format(L("MarkRows"), block.StartRow, lastRow);
            var pairs =
                block.Pairs.Count == 0 ? L("MarkSkipped") : string.Join("; ", block.Pairs.Select(Describe));
            return new BlockLine(block, $"{rows}: {pairs}", SheetMarkup.HasProblem(block));
        }

        private string Describe(ColumnPair pair)
        {
            var values = new[]
            {
                (MarkTool.Price, pair.Price),
                (MarkTool.Quantity, pair.Quantity),
                (MarkTool.Availability, pair.Availability),
            }
                .Where(v => v.Item2 != null)
                .Select(v => $"{Label(v.Item1)} {ExcelCellAddress.GetColumnLetter(v.Item2!.Value)}");
            var text = pair.HasValues ? string.Join(", ", values) : L("MarkNoValue");
            return $"{Label(MarkTool.Article)} {ExcelCellAddress.GetColumnLetter(pair.Article)} → {text}";
        }

        private string Label(MarkTool tool) => Tools.First(t => t.Tool == tool).Text;

        private string L(string key) => _localization.GetString(Resource, key);
    }
}
