using Avalonia.Controls;
using Core.Interfaces.ViewModels;

namespace Ui.Windows
{
    public partial class SettingWindow : Window
    {
        public SettingWindow(ISettingViewModel vm)
        {
            InitializeComponent();

            DataContext = vm;

            Opened += (_, _) =>
            {
                if (DataContext is ISettingViewModel settingViewModel)
                    settingViewModel.SetStorageProvider(StorageProvider);

                if (DataContext is ModelView.View.SettingViewModel vm)
                {
                    CreateNewFileWhileSaveRow.IsChecked = vm.CreateNewFileWhileSave;
                    AutoCheckUpdateRow.IsChecked = vm.AutoCheckUpdate;
                }
            };
        }
    }
}
