using Avalonia.Controls;
using Avalonia.Interactivity;
using Core.Enums;
using Core.Interfaces.ViewModels;
using Ui.ModelView.View;

namespace Ui.Windows
{
    public partial class EditLoadFilesWindow : Window
    {
        public EditLoadFilesWindow(IEditLoadFilesModel vm)
        {
            InitializeComponent();
            DataContext = vm;
        }

#if DESIGNER
        public EditLoadFilesWindow()
        {
            InitializeComponent();
        }
#endif

        public void SelectTab(FileTagEnum tab) => Tabs.SelectedIndex = tab == FileTagEnum.Source ? 1 : 0;

        // Раньше «Применить» и «Отмена» не закрывали окно: пользователь закрывал его крестиком
        // и не понимал, сохранился ли список. Теперь обе кнопки завершают работу с окном.
        private async void OnApply(object? sender, RoutedEventArgs e)
        {
            if (DataContext is EditLoadFilesViewModel vm)
                await vm.ApplyAsync();
            Close();
        }

        private void OnCancel(object? sender, RoutedEventArgs e) => Close();
    }
}
