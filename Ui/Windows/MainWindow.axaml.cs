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
            foreach (var row in this.GetVisualDescendants())
            {
                switch (row)
                {
                    case CheckBoxTaskRowControl box:
                        box.IsChecked = selected.Contains(box.Tag?.ToString() ?? string.Empty);
                        break;
                    case TextBoxTaskRowControl text:
                        text.IsChecked = selected.Contains(text.Tag?.ToString() ?? string.Empty);
                        break;
                }
            }
        }
    }
}
