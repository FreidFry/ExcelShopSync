using Avalonia.Interactivity;
using GeneratorAttributes;
using Ui.ModelView;

namespace Ui.UserControls;

public partial class CheckBoxTaskRowControl : TaskRowControl
{
    public CheckBoxTaskRowControl()
    {
        InitializeComponent();
        TaskRow.RowButtonClick += OnRowButtonClick;
    }

    [GenerateStyledProperty]
    private string tag;

    [GenerateStyledProperty]
    private bool? isChecked;

    public override void OnRowButtonClick(object? sender, RoutedEventArgs e)
    {
        var newValue = !(TaskCheckBox.IsChecked ?? false);
        TaskCheckBox.IsChecked = newValue;
        NotifyCommand(newValue);
        e.Handled = true;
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
