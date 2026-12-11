using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Ui.ModelView.Models.PriceLists;
using Ui.ModelView.View;

namespace Ui.UserControls
{
    /// <summary>Ячейка прайс-листа: цвет показывает, чем её считает программа, клик — отмечает.</summary>
    public class MarkupCell : Border
    {
        private readonly PriceListMarkupViewModel? _markup;
        private readonly int _column;
        private readonly TextBlock _text = new()
        {
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };

        /// <param name="markup"><c>null</c> — файл магазина: ячейки только показываются.</param>
        /// <param name="column">Номер колонки, с 1.</param>
        public MarkupCell(PriceListMarkupViewModel? markup, int column)
        {
            _markup = markup;
            _column = column;
            Child = _text;
            TrimmedTip.SetIsEnabled(_text, true);
            Padding = new Thickness(10, 0);
            // Без фона клик по пустой ячейке не дошёл бы.
            Background = Brushes.Transparent;
            if (markup != null)
                Cursor = new Cursor(StandardCursorType.Hand);
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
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
        }

        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            base.OnPointerPressed(e);
            if (_markup != null && DataContext is GridRow row && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
                _markup.Click(row.Number, _column);
        }

        private void OnThemeChanged(object? sender, EventArgs e) => Refresh();

        private void Refresh()
        {
            if (DataContext is not GridRow row)
                return;

            var isMerged = _markup?.IsMergedInto(row.Number, _column) == true;
            _text.Text = isMerged || _column > row.Cells.Count ? string.Empty : row.Cells[_column - 1].ReplaceLineEndings(" ");

            var role = _markup?.RoleAt(row.Number, _column);
            _text.Opacity = role == MarkTool.Stop ? 0.45 : 1;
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
