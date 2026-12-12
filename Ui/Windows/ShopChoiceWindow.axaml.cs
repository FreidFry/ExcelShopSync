using Avalonia.Controls;
using Avalonia.Interactivity;
using Ui.ModelView.Models;

namespace Ui.Windows
{
    /// <summary>Выбор магазина для файлов, к которым подошли несколько шаблонов.</summary>
    public partial class ShopChoiceWindow : Window
    {
        // Для дизайнера Avalonia.
        public ShopChoiceWindow()
        {
            InitializeComponent();
        }

        public ShopChoiceWindow(IReadOnlyList<ShopChoice> choices)
            : this()
        {
            Choices = choices;
            foreach (var choice in choices)
                choice.PropertyChanged += (_, _) =>
                    ApplyButton.IsEnabled = Choices.All(c => c.Selected != null);
            DataContext = this;
        }

        public IReadOnlyList<ShopChoice> Choices { get; } = [];

        /// <summary><c>true</c>, если магазин указан для всех файлов и выбор подтверждён.</summary>
        public bool Confirmed { get; private set; }

        private void OnApply(object? sender, RoutedEventArgs e)
        {
            Confirmed = true;
            Close();
        }

        private void OnCancel(object? sender, RoutedEventArgs e) => Close();
    }
}
