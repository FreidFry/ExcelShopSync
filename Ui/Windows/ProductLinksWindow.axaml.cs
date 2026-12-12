using System.Collections;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Core.Interfaces.Common;
using Ui.ModelView.Models.ProductLinks;
using Ui.ModelView.View;

namespace Ui.Windows
{
    /// <summary>Таблица связей артикулов: основной артикул и по колонке на каждый магазин.</summary>
    public partial class ProductLinksWindow : Window
    {
#if DESIGNER
        public ProductLinksWindow()
        {
            InitializeComponent();
        }
#endif

        public ProductLinksWindow(ProductLinksViewModel vm, ILocalizationService localization)
        {
            InitializeComponent();
            CreateColumns(vm, localization.GetString(nameof(ProductLinksWindow), "Master"));
            DataContext = vm;
            vm.RowsChanging += () => Table.CommitEdit();
            vm.RowAdded += BeginEditMaster;

            // Tunnel: сама таблица забирает часть клавиш раньше, чем они дойдут до обычного обработчика.
            Table.AddHandler(KeyDownEvent, OnTableKeyDown, RoutingStrategies.Tunnel);
        }

        private ProductLinksViewModel? ViewModel => DataContext as ProductLinksViewModel;

        // Магазины известны только при запуске, поэтому колонки собираются в коде.
        private void CreateColumns(ProductLinksViewModel vm, string masterHeader)
        {
            string[] headers = [masterHeader, .. vm.Shops];
            for (var i = 0; i < headers.Length; i++)
            {
                Table.Columns.Add(
                    new DataGridTextColumn
                    {
                        Header = headers[i],
                        Binding = new Binding($"{nameof(LinkRow.Cells)}[{i}].{nameof(LinkCell.Value)}")
                        {
                            Mode = BindingMode.TwoWay,
                        },
                        CustomSortComparer = new CellComparer(i),
                        Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                        MinWidth = 150,
                    }
                );
            }
            Table.FrozenColumnCount = 1;
        }

        private void BeginEditMaster(LinkRow row) =>
            // Строка появится в таблице только после раскладки.
            Dispatcher.UIThread.Post(
                () =>
                {
                    Table.SelectedItem = row;
                    Table.CurrentColumn = Table.Columns[0];
                    Table.ScrollIntoView(row, Table.Columns[0]);
                    Table.Focus();
                    Table.BeginEdit();
                },
                DispatcherPriority.Background
            );

        private void OnTableKeyDown(object? sender, KeyEventArgs e)
        {
            // В открытой на правку ячейке эти клавиши нужны самому полю ввода.
            if (e.Source is TextBox)
                return;

            switch (e.Key, e.KeyModifiers)
            {
                case (Key.C, KeyModifiers.Control):
                    CopyCell(sender, e);
                    break;
                case (Key.Delete, KeyModifiers.None):
                    ClearCell(sender, e);
                    break;
                case (Key.Delete, KeyModifiers.Shift):
                    if (ViewModel is { } vm)
                        ((ICommand)vm.RemoveCommand).Execute(Table.SelectedItems);
                    break;
                default:
                    return;
            }
            e.Handled = true;
        }

        private LinkCell? CurrentCell =>
            Table.SelectedItem is LinkRow row && Table.CurrentColumn is { } column
                ? row.Cells[Table.Columns.IndexOf(column)]
                : null;

        private async void CopyCell(object? sender, RoutedEventArgs e)
        {
            if (CurrentCell?.Value is { } text && Clipboard is { } clipboard)
                await clipboard.SetTextAsync(text);
        }

        private void ClearCell(object? sender, RoutedEventArgs e)
        {
            if (CurrentCell is { } cell)
                cell.Value = null;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e is { Handled: false, Key: Key.F, KeyModifiers: KeyModifiers.Control })
            {
                SearchBox.Focus();
                e.Handled = true;
            }
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            // Иначе значение, введённое в ещё открытую ячейку, пропадёт.
            Table.CommitEdit();
            base.OnClosing(e);
        }

        private sealed class CellComparer(int index) : IComparer
        {
            public int Compare(object? x, object? y) =>
                string.Compare(Value(x), Value(y), StringComparison.CurrentCultureIgnoreCase);

            private string? Value(object? row) => (row as LinkRow)?.Cells[index].Value;
        }
    }
}
