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
        public object? rightContent;

        public event EventHandler<RoutedEventArgs>? RowButtonClick;

        public virtual void OnRowButtonClick(object? sender, RoutedEventArgs e)
        {
            RowButtonClick?.Invoke(this, e);
            if (e.Handled)
                return;

            if (CommandProperty != null && Command.CanExecute(null))
            {
                Command.Execute(null);
            }
        }
    }
}
