using Avalonia.Controls;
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
            Opened += (_, _) => vm.RestoreSession();
            Closing += (_, _) =>
            {
                vm.SaveSession();
                // Несохранённый запуск при закрытии окна останавливаем.
                vm.StopRun();
            };
        }
    }
}
