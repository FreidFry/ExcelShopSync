using Avalonia.Controls;
using Avalonia.Interactivity;
using Ui.ModelView.Models.PriceLists;

namespace Ui.Windows
{
    /// <summary>Перед запуском показывает, откуда известны колонки прайс-листов, и предлагает их отметить.</summary>
    public partial class PriceListCheckWindow : Window
    {
        // Для дизайнера Avalonia.
        public PriceListCheckWindow()
        {
            InitializeComponent();
        }

        public PriceListCheckWindow(IReadOnlyList<PriceListCheck> checks)
            : this()
        {
            Checks = checks;
            foreach (var check in checks)
                check.PropertyChanged += (_, _) => UpdateContinue();
            UpdateContinue();
            DataContext = this;
        }

        public IReadOnlyList<PriceListCheck> Checks { get; } = [];

        /// <summary><c>true</c>, если нажата «Продолжить».</summary>
        public bool Confirmed { get; private set; }

        // По сдвинутой разметке запуск всё равно прервётся.
        private void UpdateContinue() =>
            ContinueButton.IsEnabled = Checks.All(c => c.State != PriceListState.Moved);

        private void OnContinue(object? sender, RoutedEventArgs e)
        {
            Confirmed = true;
            Close();
        }

        private void OnCancel(object? sender, RoutedEventArgs e) => Close();
    }
}
