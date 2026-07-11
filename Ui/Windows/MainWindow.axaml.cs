using Avalonia.Controls;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;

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
        }
    }
}
