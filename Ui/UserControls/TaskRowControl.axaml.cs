using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Ui
{
    public partial class TaskRowControl : UserControl
    {
        public TaskRowControl()
        {
            InitializeComponent();
        }

        public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<
            TaskRowControl,
            string?
        >(nameof(Text));

        public string? Text
        {
            get => GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public static readonly StyledProperty<ICommand?> CommandProperty = AvaloniaProperty.Register<
            TaskRowControl,
            ICommand?
        >(nameof(Command));

        public ICommand? Command
        {
            get => GetValue(CommandProperty);
            set => SetValue(CommandProperty, value);
        }

        public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<
            TaskRowControl,
            string?
        >(nameof(Description));

        public string? Description
        {
            get => GetValue(DescriptionProperty);
            set => SetValue(DescriptionProperty, value);
        }

        public static readonly StyledProperty<object?> RightContentProperty = AvaloniaProperty.Register<
            TaskRowControl,
            object?
        >(nameof(RightContent));

        public object? RightContent
        {
            get => GetValue(RightContentProperty);
            set => SetValue(RightContentProperty, value);
        }

        public static readonly StyledProperty<object?> LeftContentProperty = AvaloniaProperty.Register<
            TaskRowControl,
            object?
        >(nameof(LeftContent));

        public object? LeftContent
        {
            get => GetValue(LeftContentProperty);
            set => SetValue(LeftContentProperty, value);
        }

        public event EventHandler<RoutedEventArgs>? RowButtonClick;

        public virtual void OnRowButtonClick(object? sender, RoutedEventArgs e)
        {
            RowButtonClick?.Invoke(this, e);
            if (e.Handled)
                return;

            // У строки без команды (например, строка наценки) клик не должен ничего делать.
            if (Command?.CanExecute(null) == true)
                Command.Execute(null);
        }
    }
}
