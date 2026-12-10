using Avalonia.Controls;
using Avalonia.Data;
using Ui.ModelView.View;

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

        // Набор колонок у каждого листа свой, поэтому таблица собирается в коде.
        private void ShowData(SheetView? sheet)
        {
            DataTable.ItemsSource = null;
            DataTable.Columns.Clear();
            if (sheet == null)
                return;

            for (var i = 0; i < sheet.Columns.Count; i++)
            {
                var column = sheet.Columns[i];
                DataTable.Columns.Add(
                    new DataGridTextColumn
                    {
                        Header = column.Label is null ? column.Header : $"{column.Header} · {column.Label}",
                        Binding = new Binding($"[{i}]"),
                        // Длинные описания товаров не должны растягивать таблицу на несколько экранов.
                        MaxWidth = 260,
                    }
                );
            }
            DataTable.ItemsSource = sheet.Rows;
        }
    }
}
