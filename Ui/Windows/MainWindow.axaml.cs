using Avalonia.Controls;
using Avalonia.VisualTree;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;
using Ui.UserControls;

namespace Ui.Windows
{
    public partial class MainWindow : Window
    {
#if DESIGNER
        public MainWindow()
        {
            InitializeComponent();
        }
#endif

        public MainWindow(IMainViewModel vm, IWindowProvider windowProvider)
        {
            InitializeComponent();
            DataContext = vm;

            // Раскрытыми могут быть подпункты только одной задачи.
            TaskAccordion.Attach(TasksContainer);

            windowProvider.RegisterWindow(this);
            Closed += (_, _) => windowProvider.UnregisterWindow(this);

            // Восстанавливаем после открытия: подписи файлов на карточках подписываются
            // на обновления только когда карточки уже в визуальном дереве.
            Opened += (_, _) => RestoreSelection(vm);
            Closing += (_, _) =>
            {
                vm.SaveSession();
                // Несохранённый запуск при закрытии окна останавливаем.
                vm.StopRun();
            };
        }

        private void RestoreSelection(IMainViewModel vm)
        {
            var selected = vm.RestoreSession();
            // Подпункты в свёрнутых панелях тоже в визуальном дереве, поэтому восстанавливаются вместе с задачами.
            foreach (var row in this.GetVisualDescendants().OfType<CheckBoxTaskRowControl>())
                row.IsChecked = selected.Contains(row.Tag?.ToString() ?? string.Empty);
        }
    }
}
