using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Core.Interfaces.ViewModels;
using Localization;

namespace Ui.Windows
{
    public partial class ShopManagerWindow : Window
    {
        private bool _closing;

#if DESIGNER
        public ShopManagerWindow()
        {
            InitializeComponent();
        }
#endif

        public ShopManagerWindow(IShopManagerViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
        }

        // Окно не ждёт асинхронный обработчик, поэтому закрытие отменяем сразу,
        // а после ответа пользователя закрываем окно ещё раз.
        protected override async void OnClosing(WindowClosingEventArgs e)
        {
            base.OnClosing(e);
            if (_closing || e.Cancel || DataContext is not IShopManagerViewModel { HasChanges: true } vm)
                return;

            e.Cancel = true;
            try
            {
                await vm.OfferSaveAsync();
            }
            catch (Exception ex)
            {
                // Без этого ошибка записи шаблона закрывала всю программу. Окно остаётся: правки не потеряны.
                (Application.Current as App)?.HandleCommandError(ex);
                return;
            }
            _closing = true;
            Close();
        }

        private void ShowDataFormatTooltip(object? sender, RoutedEventArgs e) =>
            Process.Start(new ProcessStartInfo { FileName = SelectGuidePage(), UseShellExecute = true });

        private static string SelectGuidePage()
        {
            var language = Loc.Instance.Culture.Name;
            const string fileName = "Formats";
            var fileDirectory = Path.Combine(AppContext.BaseDirectory, "Web", "DataFormats");
            var path = Path.Combine(fileDirectory, $"{fileName}.{language}.html");
            var baseFile = Path.Combine(fileDirectory, $"{fileName}.html");

            return File.Exists(path) ? path : baseFile;
        }
    }
}
