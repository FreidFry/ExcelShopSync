using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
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
