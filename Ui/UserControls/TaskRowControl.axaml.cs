using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using System.Windows.Input;
using Ui.ModelView;

namespace Ui.UserControls;

public partial class TaskRowControl : UserControl
{
    public TaskRowControl()
    {
        InitializeComponent();
    }

    public static readonly StyledProperty<object> TagProperty =
        AvaloniaProperty.Register<TaskRowControl, object>(nameof(Tag));

    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<TaskRowControl, string>(nameof(Text));

    public static readonly StyledProperty<ICommand> CommandProperty =
        AvaloniaProperty.Register<TaskRowControl, ICommand>(nameof(Command));

    public object Tag
    {
        get => GetValue(TagProperty);
        set => SetValue(TagProperty, value);
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public ICommand Command
    {
        get => GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    private void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        var newValue = !(TaskCheckBox.IsChecked ?? false);
        TaskCheckBox.IsChecked = newValue;
        NotifyCommand(newValue);
    }

    private void NotifyCommand(bool? isChecked)
    {
        var propertyName = Tag?.ToString();
        if (string.IsNullOrEmpty(propertyName) || Command is null)
            return;

        if (!Command.CanExecute(null))
            return;

        Command.Execute(new TaskToggleParameter(propertyName, isChecked));
    }
}
