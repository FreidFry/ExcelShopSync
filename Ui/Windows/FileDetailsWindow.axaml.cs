using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Ui.ModelView.Models.PriceLists;
using Ui.ModelView.View;
using Ui.UserControls;

namespace Ui.Windows
{
    /// <summary>Сведения о файле: магазин, листы, распознанные колонки и первые строки данных.</summary>
    public partial class FileDetailsWindow : Window
    {
#if DESIGNER
        public FileDetailsWindow()
        {
            InitializeComponent();
        }
#endif

        public FileDetailsWindow(FileDetailsViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(FileDetailsViewModel.SelectedSheet))
                    ShowData(vm.SelectedSheet);
            };
            ShowData(vm.SelectedSheet);

            // Раньше таблицы: иначе нажатие с Ctrl она приняла бы за выбор строки.
            DataTable.AddHandler(PointerPressedEvent, OnTablePressed, RoutingStrategies.Tunnel);
            DataTable.AddHandler(PointerMovedEvent, OnTableMoved, RoutingStrategies.Tunnel);
            DataTable.AddHandler(PointerReleasedEvent, OnTableReleased, RoutingStrategies.Tunnel);
            DataTable.PointerCaptureLost += (_, _) => StopRange(isFinished: false);
            DataTable.AddHandler(TappedEvent, OnTableTapped, handledEventsToo: true);
            AddHandler(KeyDownEvent, OnMarkupKey, RoutingStrategies.Tunnel);
            _scrollTimer.Tick += (_, _) => ScrollRange();
            vm.Markup.RowsRequested += ShowRows;

            RangesButton.Click += (_, _) => SetRangesPinned(!_isRangesPinned);
            foreach (var area in new Control[] { RangesButton, RangesPanel })
            {
                area.PointerEntered += (_, _) => RestartRangesTimer();
                area.PointerExited += (_, _) => RestartRangesTimer();
            }
            _rangesTimer.Tick += (_, _) => ShowRanges(RangesButton.IsPointerOver || RangesPanel.IsPointerOver);
            MarkupBar.SizeChanged += (_, _) => PlaceRanges();
            vm.PropertyChanged += (_, e) =>
            {
                // Файл снова читается по шаблону магазина: размечать нечего.
                if (e.PropertyName == nameof(FileDetailsViewModel.CanMark))
                    ShowRanges(isVisible: false);
            };
            SetRangesPinned(_isRangesPinned);
        }

        // Закреплённой панель остаётся и в следующих файлах, пока программа не закрыта.
        private static bool _isRangesPinned;

        // Окошко не мелькает, когда указатель проходит мимо кнопки, и не закрывается по пути от неё к списку.
        private readonly DispatcherTimer _rangesTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };

        private void RestartRangesTimer()
        {
            _rangesTimer.Stop();
            _rangesTimer.Start();
        }

        private void UnpinRanges(object? sender, RoutedEventArgs e) => SetRangesPinned(false);

        private void SetRangesPinned(bool isPinned)
        {
            _isRangesPinned = isPinned;
            PinHint.IsVisible = !isPinned;
            UnpinButton.IsVisible = isPinned;
            ShowRanges(isVisible: isPinned);
        }

        private void ShowRanges(bool isVisible)
        {
            _rangesTimer.Stop();
            var isOpen = Markup != null && (isVisible || _isRangesPinned);
            if (isOpen)
            {
                RangesPanel.IsVisible = true;
                PlaceRanges();
            }
            else
            {
                // Закреплённое место таблица занимает сразу, а окошко прячется, когда погаснет.
                TableArea.Margin = default;
                DispatcherTimer.RunOnce(
                    () => RangesPanel.IsVisible = RangesPanel.Classes.Contains("open"),
                    TimeSpan.FromMilliseconds(180)
                );
            }
            // Гаснущее окошко не должно перехватывать щелчки по таблице.
            RangesPanel.IsHitTestVisible = isOpen;
            RangesPanel.Classes.Set("open", isOpen);
            RangesButton.Classes.Set("open", isOpen);
        }

        /// <summary>Ставит окошко под кнопку, а закреплённое — справа от таблицы, под всей панелью инструментов.</summary>
        private void PlaceRanges()
        {
            const double Gap = 12;
            if (!RangesPanel.IsVisible)
                return;
            RangesPanel.Classes.Set("pinned", _isRangesPinned);
            var buttonBottom = RangesButton.TranslatePoint(new Point(0, RangesButton.Bounds.Height), MarkupBar)?.Y ?? 0;
            RangesPanel.Margin = new Thickness(0, _isRangesPinned ? MarkupBar.Bounds.Height : buttonBottom + 6, Gap, Gap);
            TableArea.Margin = _isRangesPinned ? new Thickness(0, 0, RangesPanel.Width + 2 * Gap, 0) : default;
        }

        private void ShowRows(int first, int last)
        {
            if (DataTable.ItemsSource is IReadOnlyList<GridRow> items && first <= items.Count && !GetVisibleRows().Exists(r => r.Number >= first && r.Number <= last))
                DataTable.ScrollIntoView(items[first - 1], null);
        }

        private PriceListMarkupViewModel? Markup => DataContext is FileDetailsViewModel { CanMark: true } vm ? vm.Markup : null;

        // Пока указатель выше или ниже строк, таблица прокручивается сама, даже если мышь не двигают.
        private readonly DispatcherTimer _scrollTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
        private bool _isRange;
        private double _rangeY;

        private void OnTablePressed(object? sender, PointerPressedEventArgs e)
        {
            if (_isRange)
            {
                e.Handled = true;
                return;
            }
            var isCtrl = e.KeyModifiers.HasFlag(KeyModifiers.Control);
            var isAlt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
            if (
                Markup is not { } markup
                || (!isAlt && (!isCtrl || e.KeyModifiers.HasFlag(KeyModifiers.Shift)))
                || !e.GetCurrentPoint(DataTable).Properties.IsLeftButtonPressed
                || (e.Source as Visual)?.FindAncestorOfType<MarkupCell>(includeSelf: true) is not { DataContext: GridRow row } cell
            )
                return;

            e.Handled = true;
            // Захватывает таблица, а не ячейка: выход указателя в другую колонку или за край не прерывает диапазон.
            e.Pointer.Capture(DataTable);
            _isRange = true;
            _rangeY = e.GetPosition(DataTable).Y;
            markup.StartRange(row.Number, cell.Column, isErasing: isAlt, isRowsOnly: isCtrl);
            _scrollTimer.Start();
        }

        private void OnTableMoved(object? sender, PointerEventArgs e)
        {
            if (!_isRange)
                return;
            e.Handled = true;
            _rangeY = e.GetPosition(DataTable).Y;
            MoveRange();
        }

        private void OnTableReleased(object? sender, PointerReleasedEventArgs e)
        {
            if (!_isRange || e.InitialPressMouseButton != MouseButton.Left)
                return;
            e.Handled = true;
            StopRange(isFinished: true);
            e.Pointer.Capture(null);
        }

        private void StopRange(bool isFinished)
        {
            if (!_isRange)
                return;
            _isRange = false;
            _scrollTimer.Stop();
            if (isFinished)
                Markup?.FinishRange();
            else
                Markup?.CancelRange();
        }

        private void OnTableTapped(object? sender, TappedEventArgs e)
        {
            if (Markup is not { } markup || (e.Source as Visual)?.FindAncestorOfType<DataGridColumnHeader>(includeSelf: true) is not { } header)
                return;
            // Первая колонка таблицы — номера строк.
            var column = DataTable.Columns.ToList().FindIndex(c => Equals(c.Header, header.Content));
            if (column > 0)
                markup.ClickHeader(column, e.KeyModifiers.HasFlag(KeyModifiers.Shift));
        }

        private void OnMarkupKey(object? sender, KeyEventArgs e)
        {
            if (_isRange && e.Key == Key.Escape)
                StopRange(isFinished: false);
            else if (e.Key == Key.Escape && Markup?.CancelSwap() == true)
            {
                // Обмен отменён, больше делать нечего.
            }
            else if (!_isRange && Tabs.SelectedIndex == 1 && e is { Key: Key.Z, KeyModifiers: KeyModifiers.Control } && Markup is { } markup)
                markup.Undo();
            else
                return;
            e.Handled = true;
        }

        /// <summary>Видимые строки таблицы сверху вниз.</summary>
        private List<(int Number, double Top, double Bottom)> GetVisibleRows() =>
            [
                .. DataTable
                    .GetVisualDescendants()
                    .OfType<DataGridRow>()
                    .Where(r => r is { IsVisible: true, DataContext: GridRow })
                    .Select(r => (Row: r, Top: r.TranslatePoint(default, DataTable)?.Y))
                    .Where(r => r.Top != null)
                    .Select(r => (((GridRow)r.Row.DataContext!).Number, r.Top!.Value, r.Top.Value + r.Row.Bounds.Height))
                    .OrderBy(r => r.Number),
            ];

        private void MoveRange()
        {
            var rows = GetVisibleRows();
            if (rows.Count == 0)
                return;
            var index = rows.FindIndex(r => _rangeY < r.Bottom);
            Markup?.MoveRange(rows[index < 0 ? ^1 : index].Number);
        }

        private void ScrollRange()
        {
            if (DataTable.FindDescendantOfType<DataGridRowsPresenter>() is not { } area || DataTable.ItemsSource is not IReadOnlyList<GridRow> items)
                return;
            var top = area.TranslatePoint(default, DataTable)?.Y ?? 0;
            var bottom = top + area.Bounds.Height;
            var distance = _rangeY < top ? _rangeY - top : _rangeY > bottom ? _rangeY - bottom : 0;
            var rows = GetVisibleRows();
            if (distance == 0 || rows.Count == 0)
                return;

            // Чем дальше указатель, тем быстрее: в прайс-листе бывают тысячи строк.
            var step = 1 + (int)(Math.Abs(distance) / 15);
            var next = distance < 0 ? rows[0].Number - step : rows[^1].Number + step;
            DataTable.ScrollIntoView(items[Math.Clamp(next, 1, items.Count) - 1], null);
            DataTable.UpdateLayout();
            MoveRange();
        }

        /// <summary>Сразу открыть вкладку с данными, где отмечают колонки.</summary>
        public void ShowDataTab() => Tabs.SelectedIndex = 1;

        private bool _canClose;

        protected override async void OnClosing(WindowClosingEventArgs e)
        {
            base.OnClosing(e);
            if (_canClose || DataContext is not FileDetailsViewModel { Markup: { IsDirty: true } markup })
                return;

            // Вопрос асинхронный, поэтому сначала отменяем закрытие, а после ответа закрываем сами.
            e.Cancel = true;
            if (!await markup.ConfirmCloseAsync())
                return;
            _canClose = true;
            Close();
        }

        // Набор колонок у каждого листа свой, поэтому таблица собирается в коде.
        private void ShowData(SheetView? sheet)
        {
            DataTable.ItemsSource = null;
            DataTable.Columns.Clear();
            if (sheet == null)
                return;

            var markup = DataContext is FileDetailsViewModel { CanMark: true } vm ? vm.Markup : null;
            DataTable.Columns.Add(
                new DataGridTemplateColumn
                {
                    Header = "",
                    CellTemplate = new FuncDataTemplate<GridRow>((_, _) => CreateNumberCell()),
                    CanUserResize = false,
                }
            );
            DataTable.FrozenColumnCount = 1;
            for (var i = 0; i < sheet.Columns.Count; i++)
            {
                var column = sheet.Columns[i];
                var number = i + 1;
                DataTable.Columns.Add(
                    new DataGridTemplateColumn
                    {
                        Header = column.Label is null ? column.Letter : $"{column.Letter} · {column.Label}",
                        CellTemplate = new FuncDataTemplate<GridRow>((_, _) => new MarkupCell(markup, sheet.Merges, number)),
                        // Длинные описания товаров не должны растягивать таблицу на несколько экранов.
                        MaxWidth = 260,
                        MinWidth = 64,
                    }
                );
            }
            DataTable.ItemsSource = sheet.Rows;
        }

        // Линии — как у MarkupCell: сетка самой таблицы выключена.
        private static Border CreateNumberCell() =>
            new()
            {
                Padding = new Thickness(12, 0),
                BorderThickness = new Thickness(0, 0, 1, 1),
                [!Border.BorderBrushProperty] = new DynamicResourceExtension("Divider"),
                Child = new TextBlock
                {
                    VerticalAlignment = VerticalAlignment.Center,
                    [!TextBlock.TextProperty] = new Binding(nameof(GridRow.Number)),
                },
            };
    }
}
