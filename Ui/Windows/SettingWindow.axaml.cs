using Avalonia.Controls;
using Core.Interfaces.ViewModels;
using Ui.Interfaces;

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
            };
        }
    }
}
