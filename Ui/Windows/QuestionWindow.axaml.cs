using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Ui.Windows
{
    /// <summary>Вопрос задачи во время запуска: варианты ответа и «Применить», «Применить ко всем», «Отмена».</summary>
    public partial class QuestionWindow : Window
    {
        // Для дизайнера Avalonia.
        public QuestionWindow()
        {
            InitializeComponent();
        }

        public QuestionWindow(string title, string text, IReadOnlyList<string> options, bool canApplyToAll)
            : this()
        {
            (Title, TitleText.Text, MessageText.Text) = (title, title, text);
            OptionsList.ItemsSource = options;

            var hasOptions = options.Count > 0;
            OptionsList.IsVisible = hasOptions;
            ContinueButton.IsVisible = !hasOptions;
            ApplyButton.IsVisible = hasOptions && !canApplyToAll;
            ApplyOneButton.IsVisible = ApplyAllButton.IsVisible = hasOptions && canApplyToAll;
            // Заранее ничего не выбрано: случайный Enter не должен решать за пользователя.
            OptionsList.SelectionChanged += (_, _) =>
                ApplyButton.IsEnabled = ApplyOneButton.IsEnabled = ApplyAllButton.IsEnabled = OptionsList.SelectedIndex >= 0;
        }

        /// <summary><c>null</c> — отмена, в том числе крестиком.</summary>
        public (int Option, bool ForAll)? Answer { get; private set; }

        private void OnApply(object? sender, RoutedEventArgs e) => CloseWith(forAll: false);

        private void OnApplyAll(object? sender, RoutedEventArgs e) => CloseWith(forAll: true);

        private void OnCancel(object? sender, RoutedEventArgs e) => Close();

        private void CloseWith(bool forAll)
        {
            Answer = (OptionsList.SelectedIndex, forAll);
            Close();
        }
    }
}
