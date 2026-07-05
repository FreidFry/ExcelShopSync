using Avalonia.Controls;
using Core.Interfaces.ViewModels;
using Core.Helpers;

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
    }
}
