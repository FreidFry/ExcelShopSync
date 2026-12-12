using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.VisualTree;
using Core.Objects;
using Ui.ModelView.Models.PriceLists;
using Ui.ModelView.View;

namespace Ui.UserControls
{
    /// <summary>
    /// Ячейка прайс-листа: цвет показывает, чем её считает программа, клик — отмечает. Линии сетки рисует сама:
    /// таблица не умеет объединять ячейки, поэтому внутри объединения линий просто нет, а текст — только в первой ячейке.
    /// </summary>
    public class MarkupCell : Border
    {
        // Первая ячейка объединения под указателем. Хранит таблица, ячейки наследуют значение: так подсвечиваются
        // все части объединения, в том числе появившиеся при прокрутке.
        private static readonly AttachedProperty<Cell?> HoveredProperty =
            AvaloniaProperty.RegisterAttached<MarkupCell, Control, Cell?>("Hovered", inherits: true);

        private readonly PriceListMarkupViewModel? _markup;
        private readonly IReadOnlyDictionary<Cell, (Cell First, Cell Last)> _merges;
        private readonly int _column;

        public int Column => _column;

        private DataGrid? _table;
        private Cell? _first;

        // Полупрозрачная: под ней должен быть виден цвет отметки.
        private readonly Border _highlight = new()
        {
            Opacity = 0.08,
            IsVisible = false,
            IsHitTestVisible = false,
            [!BackgroundProperty] = new DynamicResourceExtension("TextPrimary"),
        };

        // Рамка вокруг колонок выбранного артикула; цвет отметки под ней остаётся виден.
        private readonly Border _selection = new()
        {
            IsHitTestVisible = false,
            [!BorderBrushProperty] = new DynamicResourceExtension("AccentColor"),
        };
        private readonly TextBlock _text = new()
        {
            Margin = new Thickness(10, 0),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };

        /// <param name="markup"><c>null</c> — файл магазина: ячейки только показываются.</param>
        /// <param name="merges">Объединения листа (<c>SheetDetails.Merges</c>).</param>
        /// <param name="column">Номер колонки, с 1.</param>
        public MarkupCell(
            PriceListMarkupViewModel? markup,
            IReadOnlyDictionary<Cell, (Cell First, Cell Last)> merges,
            int column
        )
        {
            _markup = markup;
            _merges = merges;
            _column = column;
            Child = new Panel { Children = { _highlight, _text, _selection } };
            TrimmedTip.SetIsEnabled(_text, true);
            this[!BorderBrushProperty] = new DynamicResourceExtension("Divider");
            // Без фона клик по пустой ячейке не дошёл бы.
            Background = Brushes.Transparent;
            if (markup != null)
                Cursor = new Cursor(StandardCursorType.Hand);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            _table = this.FindAncestorOfType<DataGrid>();
            if (_markup != null)
                _markup.MarksChanged += Refresh;
            ActualThemeVariantChanged += OnThemeChanged;
            Refresh();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            if (_markup != null)
                _markup.MarksChanged -= Refresh;
            ActualThemeVariantChanged -= OnThemeChanged;
            base.OnDetachedFromVisualTree(e);
        }

        // Таблица переиспользует ячейки для других строк.
        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            Refresh();
            if (IsPointerOver)
                _table?.SetValue(HoveredProperty, _first);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == HoveredProperty)
                RefreshHighlight();
        }

        protected override void OnPointerEntered(PointerEventArgs e)
        {
            base.OnPointerEntered(e);
            _table?.SetValue(HoveredProperty, _first);
        }

        protected override void OnPointerExited(PointerEventArgs e)
        {
            base.OnPointerExited(e);
            // Указатель мог уже войти в другую ячейку.
            if (_table?.GetValue(HoveredProperty) == _first)
                _table?.ClearValue(HoveredProperty);
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            // Нажатие с Ctrl или Alt начинает диапазон, его ведёт окно: ячейка при прокрутке уйдёт к другой строке.
            if (_markup == null || DataContext is not GridRow row || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                return;
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                _markup.ClickTo(row.Number, _column);
            else
                _markup.Click(row.Number, _column);
        }

        private void OnThemeChanged(object? sender, EventArgs e) => Refresh();

        private void RefreshHighlight()
        {
            var isInRange = _markup != null && DataContext is GridRow row && _markup.IsInRange(row.Number, _column);
            _highlight.Opacity = isInRange ? 0.25 : 0.08;
            _highlight.IsVisible = isInRange || (_first != null && GetValue(HoveredProperty) == _first);
        }

        private void Refresh()
        {
            if (DataContext is not GridRow row)
                return;

            var cell = new Cell(row.Number, _column);
            var (first, last) = _merges.TryGetValue(cell, out var merge) ? merge : (cell, cell);
            _first = first;
            RefreshHighlight();
            var text = _column > row.Cells.Count ? string.Empty : row.Cells[_column - 1];

            _text.Text = text.ReplaceLineEndings(" ");
            _text.IsVisible = cell == first;
            // Начало большого объединения может быть за пределами экрана.
            ToolTip.SetTip(this, cell == first || text.Length == 0 ? null : text);
            BorderThickness = new Thickness(0, 0, _column < last.Column ? 0 : 1, row.Number < last.Row ? 0 : 1);

            var isSelected = _markup?.IsSelected(row.Number, _column) == true;
            _selection.IsVisible = isSelected;
            if (isSelected)
                _selection.BorderThickness = new Thickness(
                    2,
                    _markup!.IsSelected(row.Number - 1, _column) ? 0 : 2,
                    2,
                    _markup.IsSelected(row.Number + 1, _column) ? 0 : 2
                );

            // По своей колонке, а не по первой в объединении: полоса отметки идёт сквозь него, не заливая его целиком.
            var role = _markup?.RoleAt(row.Number, _column);
            var brush = role switch
            {
                MarkTool.Article => "AccentSoft",
                MarkTool.Price => "WarningSoft",
                MarkTool.Quantity => "QuantitySoft",
                MarkTool.Availability => "AvailabilitySoft",
                _ => null,
            };
            Background =
                brush != null && this.TryFindResource(brush, ActualThemeVariant, out var found) && found is IBrush value
                    ? value
                    : Brushes.Transparent;
        }
    }
}
