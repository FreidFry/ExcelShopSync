using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Interactivity;
using GeneratorAttributes;

namespace Ui
{
    public partial class TaskRowControl : UserControl
    {
        public TaskRowControl()
        {
            InitializeComponent();
        }

        [GenerateStyledProperty]
        private string text;

        [GenerateStyledProperty]
        private ICommand command;

        [GenerateStyledProperty]
        private string? description;

        [GenerateStyledProperty]
        public object? rightContent;

        [GenerateStyledProperty]
        private object? leftContent;

        public event EventHandler<RoutedEventArgs>? RowButtonClick;

        public virtual void OnRowButtonClick(object? sender, RoutedEventArgs e)
        {
            RowButtonClick?.Invoke(this, e);
            if (e.Handled)
                return;

            // CommandProperty — статическое поле и никогда не null; проверять нужно сам Command:
            // у строки без команды (например, строка наценки) клик ронял приложение.
            if (Command?.CanExecute(null) == true)
                Command.Execute(null);
        }
    }
}
